using System;
using System.Linq;
using HadalSalvage.EditorTools;
using HadalSalvage.Generation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HadalSalvage.Tests.EditMode
{
    public sealed class RoomValidatorTests
    {
        private const int TestFloorLayer = 2;

        [Test]
        public void Validate_RejectsOffGridBoundsBadSocketsAndTriggerFloors()
        {
            var root = new GameObject("Room");
            try
            {
                var metadata = root.AddComponent<RoomMetadata>();
                metadata.ConfigureForProceduralSetup("room", RoomRole.Standard,
                    new Bounds(Vector3.up * 2f, new Vector3(7.9f, 4f, 8f)));
                var socket = new GameObject("Socket").AddComponent<DoorSocket>();
                socket.transform.SetParent(root.transform, false);
                socket.transform.localPosition = Vector3.forward * 2f;
                var floor = new GameObject("Floor").AddComponent<BoxCollider>();
                floor.transform.SetParent(root.transform, false);
                floor.gameObject.layer = TestFloorLayer;
                floor.isTrigger = true;

                string[] errors = RoomPrefabValidation.Validate(root, TestFloorLayer);
                Assert.That(errors[0], Is.Null);
                Assert.That(errors.Skip(1).Take(4), Is.All.Not.Null);
                Assert.That(errors[5], Is.Null);

                metadata.ConfigureForProceduralSetup("room", RoomRole.Connector,
                    new Bounds(Vector3.up * 2f, new Vector3(8f, 4f, 8f)));
                socket.transform.localPosition = Vector3.forward * 4f;
                socket.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                floor.isTrigger = false;
                Assert.That(RoomPrefabValidation.Validate(root, TestFloorLayer)[2], Is.Not.Null);

                socket.transform.localRotation = Quaternion.identity;
                Assert.That(RoomPrefabValidation.Validate(root, TestFloorLayer), Is.All.Null);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AutoWrap_SavesNestedPrefabWithGridBoundsAndPreservesSource()
        {
            const string parent = "Assets/_Project/Tests/EditMode";
            string name = "RoomValidatorTest_" + Guid.NewGuid().ToString("N");
            string folder = parent + "/" + name;
            var art = new GameObject("Room_Test_Art");
            try
            {
                AssetDatabase.CreateFolder(parent, name);
                var floor = new GameObject("Floor").AddComponent<BoxCollider>();
                floor.gameObject.layer = TestFloorLayer;
                floor.transform.SetParent(art.transform, false);
                floor.center = new Vector3(0f, -0.25f, 0f);
                floor.size = new Vector3(7.8f, 0.5f, 8f);
                var socket = new GameObject("Socket").AddComponent<DoorSocket>();
                socket.transform.SetParent(art.transform, false);
                socket.transform.localPosition = Vector3.forward * 4f;
                art.AddComponent<LootSpawnPoint>();
                string sourcePath = folder + "/Room_Test_Art.prefab";
                string wrapperPath = folder + "/Room_Test.prefab";
                GameObject source = PrefabUtility.SaveAsPrefabAsset(art, sourcePath);

                GameObject wrapper = RoomArtWrapper.Create(source, wrapperPath);
                Assert.That(AssetDatabase.GetAssetPath(wrapper), Is.EqualTo(wrapperPath));
                Assert.That(wrapper.GetComponent<RoomMetadata>().GetLocalBounds().size.x, Is.EqualTo(8f));
                Assert.That(wrapper.GetComponent<BoxCollider>().isTrigger, Is.True);
                var nested = wrapper.transform.GetChild(0).gameObject;
                Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(nested), Is.EqualTo(source));
                Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath).GetComponent<RoomMetadata>(), Is.Null);
                Assert.That(RoomPrefabValidation.Validate(wrapper, TestFloorLayer), Is.All.Null);
                Assert.Throws<InvalidOperationException>(() => RoomArtWrapper.Create(source, wrapperPath));
            }
            finally
            {
                Object.DestroyImmediate(art);
                AssetDatabase.DeleteAsset(folder);
            }
        }
    }
}
