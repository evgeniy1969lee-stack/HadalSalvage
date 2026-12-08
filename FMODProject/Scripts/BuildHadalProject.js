// Собирает содержимое проекта HADAL SALVAGE в FMOD Studio: шины, параметры, события, петли, автоматизация.
// Запуск (Studio должен быть закрыт), из корня Unity-проекта:
//   "C:\Program Files\FMOD SoundSystem\FMOD Studio 2.03.15\fmodstudiocl.exe" -script FMODProject\Scripts\BuildHadalProject.js FMODProject\HadalSalvage\HadalSalvage.fspro
// Затем банки: fmodstudiocl.exe -build FMODProject\HadalSalvage\HadalSalvage.fspro, и в Unity FMOD -> Refresh Banks.
// Пути событий и имена параметров должны совпадать с Assets/_Project/Scripts/Audio/AudioIds.cs.
// Звуки — синтетические заглушки из PlaceholderAudio\ (GenerateSounds.ps1, GenerateMoreSounds.ps1).

var ws = studio.project.workspace;
var master = ws.mixer.masterBus;
var AUDIO_DIR = studio.project.filePath.replace(/\\/g, "/").replace(/\/HadalSalvage\/[^\/]*$/, "") + "/PlaceholderAudio/";
var PT = studio.project.parameterType;
var errors = 0;

function log(s) { studio.system.print(s); }
function step(name, fn) {
    try { return fn(); } catch (e) { errors++; log("!! ОШИБКА в '" + name + "': " + e); return null; }
}
function removeIfExists(path) {
    var o = studio.project.lookup(path);
    if (o) studio.project.deleteObject(o);
}

// ---------- идемпотентность ----------
["event:/Player", "event:/Ambience", "event:/Enemies", "event:/Tools", "event:/Interact", "event:/UI"].forEach(removeIfExists);
["OxygenRatio", "HoldBreath", "Occlusion", "Intensity", "Speed", "Leak"].forEach(function (p) {
    for (var i = 0; i < 4; i++) removeIfExists("parameter:/" + p);   // локальные пресеты могли размножиться
});
var BUSES = ["SFX", "Ambience", "UI", "Voice", "Music", "MusicDuck"];
BUSES.forEach(function (b) { removeIfExists("bus:/" + b); });

// ---------- шины: Music -> MusicDuck -> Master, остальные прямо в Master ----------
var buses = {};
function makeBus(name, output) {
    var b = studio.project.create("MixerGroup");
    b.name = name;
    b.relationships.output.add(output);
    buses[name] = b;
}
step("buses", function () {
    makeBus("MusicDuck", master); makeBus("Music", buses.MusicDuck);
    makeBus("SFX", master); makeBus("Ambience", master); makeBus("UI", master); makeBus("Voice", master);
});

// ---------- глобальные параметры ----------
function globalParam(name, init) {
    var p = ws.addGameParameter({ name: name, type: PT.User, min: 0, max: 1 });
    p.isGlobal = true; p.initialValue = init;
}
step("globals", function () { globalParam("OxygenRatio", 1); globalParam("HoldBreath", 0); });

// Кривая автоматизации принимает не прокси события, а сам параметр проекта (GameParameter) из пресета.
function P(name) { return studio.project.lookup("parameter:/" + name).parameter; }
function automate(target, prop, param, points) {
    var c = target.addAutomator(prop).addAutomationCurve(param);
    for (var i = 0; i < points.length; i++) c.addAutomationPoint(points[i][0], points[i][1]);
}

function folderPath(path) {
    var parts = path.split("/"), parent = ws.masterEventFolder;
    for (var i = 0; i < parts.length; i++) {
        var found = null;
        for (var k = 0; k < parent.items.length; k++)
            if (parent.items[k].entity === "EventFolder" && parent.items[k].name === parts[i]) found = parent.items[k];
        if (!found) { found = studio.project.create("EventFolder"); found.name = parts[i]; found.folder = parent; }
        parent = found;
    }
    return parent;
}

// Звуки перегенерируются скриптами .ps1 — старую копию в проекте Studio удаляем и импортируем заново (один раз за прогон).
var reimported = {};
function audioFile(file) {
    var existing = studio.project.lookup("asset:/" + file);
    if (existing && reimported[file]) return existing;
    if (existing) studio.project.deleteObject(existing);
    reimported[file] = true;
    var a = studio.project.importAudioFile(AUDIO_DIR + file);
    if (!a) throw "не импортировался " + file;
    return a;
}
function fileLength(a, fallback) { return (a.length && a.length > 0) ? a.length : fallback; }

var masterBank = studio.project.lookup("bank:/Master");

/* Описание события:
   path      "Папка/Имя"
   files     один wav или несколько (MultiSound со случайным выбором)
   loop      петля: инструмент зациклен + loop region на всю длину (без него событие замолкает, когда курсор уходит за звук)
   spatial   3D (спатиализатор), min/max — дистанция затухания
   bus       SFX | Ambience | UI
   volume    базовая громкость мастер-трека, дБ (если громкость не автоматизирована)
   pitchRand разброс высоты в полутонах для вариативности
   local     локальный параметр {name, auto: [[свойство, точки]...]}
   globals   автоматизация глобальными параметрами {name: [[свойство, точки]...]}  */
function makeEvent(d) {
    var slash = d.path.lastIndexOf("/");
    var ev = ws.addEvent(d.path.substring(slash + 1), !!d.spatial);
    ev.folder = folderPath(d.path.substring(0, slash));
    var files = typeof d.files === "string" ? [d.files] : d.files;
    var track = ev.addGroupTrack("Audio");
    var assets = files.map(audioFile);
    var len = fileLength(assets[0], d.length || 2);
    var snd;
    if (assets.length === 1) {
        snd = track.addSound(ev.timeline, "SingleSound", 0, len);
        snd.relationships.audioFile.add(assets[0]);
    } else {
        snd = track.addSound(ev.timeline, "MultiSound", 0, len);
        assets.forEach(function (a) {
            var s = studio.project.create("SingleSound");
            s.relationships.audioFile.add(a);
            snd.relationships.sounds.add(s);
        });
    }
    snd.length = len;
    if (d.loop) {
        snd.looping = true;
        var lr = studio.project.create("LoopRegion");
        lr.position = 0; lr.length = len;
        lr.relationships.timeline.add(ev.timeline);
        lr.relationships.markerTrack.add(ev.markerTracks[0]);
    }
    if (d.pitchRand) step(d.path + " pitchRand", function () {
        var m = snd.addModulator("RandomizerModulator", "pitch");
        m.amount = d.pitchRand;
    });
    if (d.bus) ev.mixerInput.relationships.output.add(buses[d.bus]);
    if (masterBank) ev.relationships.banks.add(masterBank);

    var mg = ev.masterTrack.mixerGroup;
    if (d.volume !== undefined) mg.volume = d.volume;
    if (d.spatial) {
        var chain = ev.mixer.masterBus.effectChain;
        for (var i = 0; i < chain.effects.length; i++) {
            var fx = chain.effects[i];
            if (fx.entity === "SpatialiserEffect") {
                fx.overrideRange = true;
                fx.minimumDistance = d.min || 1;
                fx.maximumDistance = d.max || 30;
            }
        }
    }
    if (d.globals) for (var g in d.globals) {
        ev.addGameParameter(studio.project.lookup("parameter:/" + g));
        d.globals[g].forEach(function (a) { applyAuto(mg, a, P(g)); });
    }
    if (d.local) {
        ev.addGameParameter({ name: d.local.name, type: PT.User, min: 0, max: 1 });
        var lp = P(d.local.name);
        d.local.auto.forEach(function (a) { applyAuto(mg, a, lp); });
    }
    return ev;
}
function applyAuto(mg, a, param) {
    if (a[0] === "lowpass") automate(mg.effectChain.addEffect("LowpassEffect"), "cutoff", param, a[1]);
    else automate(mg, a[0], param, a[1]);
}

// ---------- таблица событий ----------
var EVENTS = [
    // игрок
    { path: "Player/Breath", files: "breath_loop.wav", loop: true, bus: "SFX",
      globals: { OxygenRatio: [["pitch", [[0, 4], [0.5, 1.5], [1, 0]]], ["volume", [[0, 3], [1, -2]]]],
                 HoldBreath: [["volume", [[0, 0], [0.3, -40], [1, -80]]]] } },
    { path: "Player/Heartbeat", files: "heartbeat_loop.wav", loop: true, bus: "SFX",
      globals: { HoldBreath: [["volume", [[0, -40], [0.4, -14], [1, 4]]], ["pitch", [[0, 0], [1, 5]]]] } },
    { path: "Player/SuitLeak", files: "suit_leak_loop.wav", loop: true, bus: "SFX",
      local: { name: "Leak", auto: [["volume", [[0, -60], [0.1, -18], [1, 2]]], ["pitch", [[0, -2], [1, 2]]]] } },
    { path: "Player/Footstep", files: ["footstep_1.wav", "footstep_2.wav", "footstep_3.wav", "footstep_4.wav"], bus: "SFX", pitchRand: 2,
      local: { name: "Intensity", auto: [["volume", [[0, -5], [1, 2]]]] } },
    { path: "Player/SwimMove", files: "swim_move_loop.wav", loop: true, bus: "SFX",
      local: { name: "Speed", auto: [["volume", [[0, -60], [0.15, -32], [1, -12]]], ["pitch", [[0, -2], [1, 2]]]] } },
    { path: "Player/SwimDash", files: "swim_dash.wav", bus: "SFX", volume: -2, pitchRand: 2 },
    { path: "Player/BootsOn", files: "boots_on.wav", bus: "SFX", volume: -2 },
    { path: "Player/BootsOff", files: "boots_off.wav", bus: "SFX", volume: -4 },
    { path: "Player/VisorCrack", files: "visor_crack.wav", bus: "SFX" },
    // инструменты
    { path: "Tools/Harpoon/Fire", files: "harpoon_fire.wav", bus: "SFX", pitchRand: 1 },
    { path: "Tools/Harpoon/Reload", files: "harpoon_reload.wav", bus: "SFX", volume: -3 },
    { path: "Tools/Harpoon/Impact", files: "harpoon_impact.wav", bus: "SFX", spatial: true, min: 1, max: 35, pitchRand: 2 },
    { path: "Tools/Cutter/Loop", files: "cutter_loop.wav", loop: true, bus: "SFX", volume: -3 },
    { path: "Tools/Flashlight/Click", files: "flashlight_click.wav", bus: "SFX", volume: -6 },
    { path: "Tools/Sonar/Ping", files: "sonar_ping.wav", bus: "SFX", volume: -2 },
    { path: "Tools/Switch", files: "tool_switch.wav", bus: "SFX", volume: -6, pitchRand: 1 },
    { path: "Tools/Patch/Spray", files: "patch_spray_loop.wav", loop: true, bus: "SFX", volume: -4 },
    { path: "Tools/Patch/Done", files: "patch_done.wav", bus: "SFX" },
    { path: "Tools/Flare/Throw", files: "flare_throw.wav", bus: "SFX", volume: -2 },
    { path: "Tools/Flare/Burn", files: "flare_burn_loop.wav", loop: true, bus: "SFX", spatial: true, min: 1, max: 20, volume: -4 },
    // взаимодействие и UI
    { path: "Interact/LockerEnter", files: "locker_enter.wav", bus: "SFX", volume: 1 },
    { path: "Interact/LockerExit", files: "locker_exit.wav", bus: "SFX", volume: -2 },
    { path: "UI/InventoryOpen", files: "inventory_open.wav", bus: "UI", volume: -4 },
    { path: "UI/InventoryClose", files: "inventory_close.wav", bus: "UI", volume: -4 },
    // эмбиент
    { path: "Ambience/AbyssBed", files: "abyss_bed_loop.wav", loop: true, bus: "Ambience", volume: -1 },
    { path: "Ambience/StationHum", files: "station_hum_loop.wav", loop: true, bus: "Ambience", volume: -18 },
    { path: "Ambience/HullCreak", files: "hull_creak.wav", bus: "Ambience", spatial: true, min: 2, max: 45, pitchRand: 3 },
    { path: "Ambience/Bubbles", files: "bubbles.wav", bus: "Ambience", spatial: true, min: 1, max: 30, pitchRand: 3 },
    { path: "Ambience/DistantRumble", files: "distant_rumble.wav", bus: "Ambience", spatial: true, min: 10, max: 120 },
    { path: "Ambience/MetalKnock", files: "metal_knock.wav", bus: "Ambience", spatial: true, min: 3, max: 60, pitchRand: 3 },
    { path: "Ambience/Drips", files: "drips.wav", bus: "Ambience", spatial: true, min: 1, max: 20, pitchRand: 2 },
    { path: "Ambience/LeviathanCall", files: "leviathan_call.wav", bus: "Ambience", spatial: true, min: 30, max: 200 },
    { path: "Ambience/LampBuzz", files: "lamp_buzz_loop.wav", loop: true, bus: "Ambience", spatial: true, min: 0.5, max: 5, volume: -16 },
    // враги
    { path: "Enemies/Stalker/Radio", files: "stalker_radio_loop.wav", loop: true, bus: "SFX", spatial: true, min: 2, max: 40,
      local: { name: "Occlusion", auto: [["volume", [[0, 3], [0.15, 0], [1, -14]]], ["lowpass", [[0, 22000], [0.3, 6000], [1, 700]]]] } }
];

EVENTS.forEach(function (d) { step(d.path, function () { makeEvent(d); }); });

// ---------- «Мы под водой, внутри корпуса»: окружение всегда глухое, задержка дыхания глушит ещё сильнее ----------
step("Ambience bus Low-Pass", function () {
    automate(buses.Ambience.effectChain.addEffect("LowpassEffect"), "cutoff", P("HoldBreath"), [[0, 1600], [0.3, 1000], [1, 450]]);
});
// Свои звуки (шаги, инструменты) слышны через шлем и воду: срезаем верх, чтобы не было «звонкого пляжа».
step("SFX bus Low-Pass", function () {
    var fx = buses.SFX.effectChain.addEffect("LowpassEffect");
    fx.cutoff = 4200;
});

// ---------- итог ----------
var missing = 0;
EVENTS.forEach(function (d) { if (!studio.project.lookup("event:/" + d.path)) { missing++; log("НЕТ event:/" + d.path); } });
log("событий: " + (EVENTS.length - missing) + "/" + EVENTS.length + ", ошибок: " + errors);

studio.project.save();
log("проект сохранён");
