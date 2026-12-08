// Проверка собранного проекта: петли с loop region, длины звуков, модуляторы, кривые автоматизации с параметром.
// Запуск: fmodstudiocl -script FMODProject\Scripts\VerifyProject.js FMODProject\HadalSalvage\HadalSalvage.fspro
var bad = 0, events = 0;
function walk(folder, path) {
    for (var i = 0; i < folder.items.length; i++) {
        var it = folder.items[i];
        if (it.entity === "EventFolder") walk(it, path + it.name + "/");
        else if (it.entity === "Event") check(it, path + it.name);
    }
}
function check(ev, path) {
    events++;
    var snd = ev.groupTracks[0].modules[0];
    var loops = 0;
    for (var m = 0; m < ev.markerTracks.length; m++)
        for (var k = 0; k < ev.markerTracks[m].markers.length; k++)
            if (ev.markerTracks[m].markers[k].entity === "LoopRegion") loops++;
    var curvesBad = 0, curves = 0;
    var mg = ev.masterTrack.mixerGroup;
    var targets = [mg];
    for (var e = 0; e < mg.effectChain.effects.length; e++) targets.push(mg.effectChain.effects[e]);
    targets.forEach(function (t) {
        for (var a = 0; a < t.automators.length; a++)
            for (var c = 0; c < t.automators[a].automationCurves.length; c++) { curves++; if (!t.automators[a].automationCurves[c].parameter) curvesBad++; }
    });
    var problem = (snd.looping && loops === 0) || curvesBad > 0 || ev.banks.length === 0;
    if (problem) bad++;
    studio.system.print((problem ? "BAD " : "OK  ") + path + "  len=" + snd.length.toFixed(2) + (snd.looping ? " loop region=" + loops : "") +
        " mods=" + snd.modulators.length + " curves=" + curves + (curvesBad ? " (без параметра " + curvesBad + ")" : "") + " banks=" + ev.banks.length);
}
walk(studio.project.workspace.masterEventFolder, "event:/");
studio.system.print("событий: " + events + ", проблемных: " + bad);
