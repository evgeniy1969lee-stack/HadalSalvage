using System;
using System.Globalization;
using System.IO;
using System.Text;
using HadalSalvage.Inventory;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HadalSalvage.SaveSystem
{
    public enum SaveLoadStatus
    {
        Success = 0,
        NotFound = 1,
        Corrupted = 2,
        NewerVersionUnsupported = 3,
        Error = 4
    }

    public readonly struct SaveOperationResult
    {
        public bool Success { get; }
        public string FilePath { get; }
        public string BackupPath { get; }
        public string ErrorMessage { get; }

        public SaveOperationResult(bool success, string filePath, string backupPath, string errorMessage = null)
        {
            Success = success;
            FilePath = filePath ?? string.Empty;
            BackupPath = backupPath ?? string.Empty;
            ErrorMessage = errorMessage ?? string.Empty;
        }
    }

    public readonly struct SaveLoadResult
    {
        public SaveLoadStatus Status { get; }
        public SaveGameData Data { get; }
        public bool LoadedFromBackup { get; }
        public int MigratedFromVersion { get; }
        public string ErrorMessage { get; }

        public bool IsSuccess => Status == SaveLoadStatus.Success && Data != null;
        public bool WasMigrated => MigratedFromVersion > 0 && Data != null && MigratedFromVersion < Data.SchemaVersion;

        public SaveLoadResult(
            SaveLoadStatus status,
            SaveGameData data,
            bool loadedFromBackup = false,
            int migratedFromVersion = 0,
            string errorMessage = null)
        {
            Status = status;
            Data = data;
            LoadedFromBackup = loadedFromBackup;
            MigratedFromVersion = migratedFromVersion;
            ErrorMessage = errorMessage ?? string.Empty;
        }
    }

    /// <summary>
    /// Crash-safe JSON save service powered by Newtonsoft.Json:
    /// - Atomic writes: serialize -> .tmp (WriteThrough + Flush(true)) -> atomic replace -> previous file rotated to .bak.
    /// - Defensive load: validates schemaVersion, runs step-by-step migrations, refuses newer unsupported versions,
    ///   and automatically falls back to .bak if the primary save file is missing, truncated, or corrupted.
    /// - Default save root is a single folder under persistentDataPath/Saves for Steam Auto-Cloud compatibility.
    /// </summary>
    public sealed class JsonSaveService
    {
        public const string DefaultSlotName = "slot_1";
        private const string SaveFileExtension = ".json";
        private const string TempSuffix = ".tmp";
        private const string BackupSuffix = ".bak";

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            Culture = CultureInfo.InvariantCulture,
            TypeNameHandling = TypeNameHandling.None,
            NullValueHandling = NullValueHandling.Include,
            ObjectCreationHandling = ObjectCreationHandling.Replace
        };

        public string SaveDirectory { get; }

        public JsonSaveService(string saveDirectory = null)
        {
            SaveDirectory = string.IsNullOrWhiteSpace(saveDirectory)
                ? Path.Combine(Application.persistentDataPath, "Saves")
                : saveDirectory;
        }

        public string GetSlotPath(string slotName = DefaultSlotName)
        {
            string safeName = SanitizeSlotName(slotName);
            return Path.Combine(SaveDirectory, safeName + SaveFileExtension);
        }

        public static string GetBackupPath(string filePath)
        {
            return filePath + BackupSuffix;
        }

        public static string GetTempPath(string filePath)
        {
            return filePath + TempSuffix;
        }

        public bool SlotExists(string slotName = DefaultSlotName)
        {
            string primary = GetSlotPath(slotName);
            return File.Exists(primary) || File.Exists(GetBackupPath(primary));
        }

        public void DeleteSlot(string slotName = DefaultSlotName)
        {
            string primary = GetSlotPath(slotName);
            TryDeleteFileQuietly(primary);
            TryDeleteFileQuietly(GetBackupPath(primary));
            TryDeleteFileQuietly(GetTempPath(primary));
        }

        public SaveOperationResult Save(SaveGameData data, string slotName = DefaultSlotName)
        {
            string filePath = GetSlotPath(slotName);
            return SaveToPath(filePath, data);
        }

        public SaveOperationResult SaveToPath(string filePath, SaveGameData data)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return new SaveOperationResult(false, string.Empty, string.Empty, "Save file path is empty.");
            }

            if (data == null)
            {
                return new SaveOperationResult(false, filePath, GetBackupPath(filePath), "SaveGameData is null.");
            }

            string tmpPath = GetTempPath(filePath);
            string backupPath = GetBackupPath(filePath);

            try
            {
                string parentDir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
                {
                    Directory.CreateDirectory(parentDir);
                }

                data.SchemaVersion = SaveGameData.CurrentSchemaVersion;
                data.SavedUtcIso = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
                data.Sanitize();

                string json = JsonConvert.SerializeObject(data, SerializerSettings);
                byte[] payloadBytes = Utf8NoBom.GetBytes(json);

                // 1. Write full payload to sibling .tmp file and flush directly to disk.
                using (var stream = new FileStream(
                    tmpPath,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 4096,
                    options: FileOptions.WriteThrough))
                {
                    stream.Write(payloadBytes, 0, payloadBytes.Length);
                    stream.Flush(flushToDisk: true);
                }

                // 2. Atomically promote .tmp -> main file while rotating previous main file -> .bak.
                if (File.Exists(filePath))
                {
                    ReplaceAtomicWithBackup(tmpPath, filePath, backupPath);
                }
                else
                {
                    File.Move(tmpPath, filePath);
                }

                return new SaveOperationResult(true, filePath, File.Exists(backupPath) ? backupPath : string.Empty);
            }
            catch (Exception ex)
            {
                TryDeleteFileQuietly(tmpPath);
                return new SaveOperationResult(false, filePath, File.Exists(backupPath) ? backupPath : string.Empty, ex.Message);
            }
        }

        public SaveLoadResult Load(string slotName = DefaultSlotName)
        {
            string filePath = GetSlotPath(slotName);
            return LoadFromPath(filePath);
        }

        public SaveLoadResult LoadFromPath(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return new SaveLoadResult(SaveLoadStatus.Error, null, errorMessage: "Save file path is empty.");
            }

            string backupPath = GetBackupPath(filePath);
            bool primaryExists = File.Exists(filePath);
            bool backupExists = File.Exists(backupPath);

            if (!primaryExists && !backupExists)
            {
                return new SaveLoadResult(SaveLoadStatus.NotFound, null, errorMessage: "Save slot not found.");
            }

            string primaryError = string.Empty;
            if (primaryExists)
            {
                SaveLoadResult primaryResult = TryParseAndMigrateFile(filePath, loadedFromBackup: false);
                if (primaryResult.IsSuccess || primaryResult.Status == SaveLoadStatus.NewerVersionUnsupported)
                {
                    return primaryResult;
                }

                primaryError = primaryResult.ErrorMessage;
            }

            if (backupExists)
            {
                SaveLoadResult backupResult = TryParseAndMigrateFile(backupPath, loadedFromBackup: true);
                if (backupResult.IsSuccess || backupResult.Status == SaveLoadStatus.NewerVersionUnsupported)
                {
                    return backupResult;
                }

                return new SaveLoadResult(
                    SaveLoadStatus.Corrupted,
                    null,
                    errorMessage: $"Primary save failed ({primaryError}); backup also failed ({backupResult.ErrorMessage}).");
            }

            return new SaveLoadResult(
                SaveLoadStatus.Corrupted,
                null,
                errorMessage: string.IsNullOrEmpty(primaryError) ? "Primary save is corrupted and no backup exists." : primaryError);
        }

        private static SaveLoadResult TryParseAndMigrateFile(string path, bool loadedFromBackup)
        {
            string rawJson;
            try
            {
                rawJson = File.ReadAllText(path, Utf8NoBom);
            }
            catch (Exception ex)
            {
                return new SaveLoadResult(SaveLoadStatus.Error, null, loadedFromBackup, errorMessage: ex.Message);
            }

            if (string.IsNullOrWhiteSpace(rawJson))
            {
                return new SaveLoadResult(SaveLoadStatus.Corrupted, null, loadedFromBackup, errorMessage: "Save file is empty.");
            }

            JObject root;
            try
            {
                root = JObject.Parse(rawJson);
            }
            catch (JsonException ex)
            {
                return new SaveLoadResult(SaveLoadStatus.Corrupted, null, loadedFromBackup, errorMessage: ex.Message);
            }

            JToken versionToken = root["schemaVersion"];
            if (versionToken == null || versionToken.Type != JTokenType.Integer)
            {
                return new SaveLoadResult(SaveLoadStatus.Corrupted, null, loadedFromBackup, errorMessage: "Missing or invalid integer schemaVersion.");
            }

            int originalVersion = versionToken.Value<int>();
            if (originalVersion < 1)
            {
                return new SaveLoadResult(SaveLoadStatus.Corrupted, null, loadedFromBackup, errorMessage: $"Invalid schemaVersion: {originalVersion}.");
            }

            if (originalVersion > SaveGameData.CurrentSchemaVersion)
            {
                return new SaveLoadResult(
                    SaveLoadStatus.NewerVersionUnsupported,
                    null,
                    loadedFromBackup,
                    migratedFromVersion: originalVersion,
                    errorMessage: $"Save schemaVersion {originalVersion} is newer than supported version {SaveGameData.CurrentSchemaVersion}.");
            }

            if (!TryMigrateInPlace(root, originalVersion, out string migrationError))
            {
                return new SaveLoadResult(SaveLoadStatus.Corrupted, null, loadedFromBackup, errorMessage: migrationError);
            }

            try
            {
                JsonSerializer serializer = JsonSerializer.Create(SerializerSettings);
                SaveGameData data = root.ToObject<SaveGameData>(serializer);
                if (data == null)
                {
                    return new SaveLoadResult(SaveLoadStatus.Corrupted, null, loadedFromBackup, errorMessage: "Deserialized SaveGameData was null.");
                }

                data.SchemaVersion = SaveGameData.CurrentSchemaVersion;
                data.Sanitize();

                return new SaveLoadResult(
                    SaveLoadStatus.Success,
                    data,
                    loadedFromBackup: loadedFromBackup,
                    migratedFromVersion: originalVersion);
            }
            catch (Exception ex)
            {
                return new SaveLoadResult(SaveLoadStatus.Corrupted, null, loadedFromBackup, errorMessage: ex.Message);
            }
        }

        private static bool TryMigrateInPlace(JObject root, int startVersion, out string error)
        {
            error = string.Empty;
            int version = startVersion;

            while (version < SaveGameData.CurrentSchemaVersion)
            {
                switch (version)
                {
                    case 1:
                        MigrateV1ToV2(root);
                        version = 2;
                        break;

                    default:
                        error = $"No migration path defined from schemaVersion {version}.";
                        return false;
                }
            }

            root["schemaVersion"] = SaveGameData.CurrentSchemaVersion;
            return true;
        }

        /// <summary>
        /// Migrates legacy v1 schema fields to v2:
        /// - "money" -> "credits"
        /// - "unlockedSector" -> "highestUnlockedSector"
        /// - Adds default backpackWidth (6), backpackHeight (4), discoveredLoreNoteIds, and activeContractIds.
        /// </summary>
        private static void MigrateV1ToV2(JObject root)
        {
            if (root["credits"] == null && root["money"] != null)
            {
                root["credits"] = root["money"];
                root.Remove("money");
            }

            if (root["highestUnlockedSector"] == null && root["unlockedSector"] != null)
            {
                root["highestUnlockedSector"] = root["unlockedSector"];
                root.Remove("unlockedSector");
            }

            if (root["backpackWidth"] == null)
            {
                root["backpackWidth"] = PlayerInventoryLoadout.DefaultBackpackWidth;
            }

            if (root["backpackHeight"] == null)
            {
                root["backpackHeight"] = PlayerInventoryLoadout.DefaultBackpackHeight;
            }

            if (root["discoveredLoreNoteIds"] == null)
            {
                root["discoveredLoreNoteIds"] = new JArray();
            }

            if (root["activeContractIds"] == null)
            {
                root["activeContractIds"] = new JArray();
            }

            root["schemaVersion"] = 2;
        }

        private static void ReplaceAtomicWithBackup(string tmpPath, string targetPath, string backupPath)
        {
            try
            {
                File.Replace(tmpPath, targetPath, backupPath, ignoreMetadataErrors: true);
            }
            catch (PlatformNotSupportedException)
            {
                File.Copy(targetPath, backupPath, overwrite: true);
                File.Delete(targetPath);
                File.Move(tmpPath, targetPath);
            }
        }

        private static string SanitizeSlotName(string slotName)
        {
            if (string.IsNullOrWhiteSpace(slotName))
            {
                return DefaultSlotName;
            }

            string trimmed = slotName.Trim();
            var sb = new StringBuilder(trimmed.Length);
            for (int i = 0; i < trimmed.Length; i++)
            {
                char ch = trimmed[i];
                if (char.IsLetterOrDigit(ch) || ch == '_' || ch == '-')
                {
                    sb.Append(ch);
                }
            }

            return sb.Length > 0 ? sb.ToString() : DefaultSlotName;
        }

        private static void TryDeleteFileQuietly(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Best-effort cleanup only.
            }
        }
    }
}
