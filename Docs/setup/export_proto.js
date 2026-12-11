// Exporta dados do protoF (somente leitura) para JSON. Uso: node export_proto.js <protoF> <saida>
const fs = require('fs'), path = require('path'), vm = require('vm');
const [, , proto, out] = process.argv;
const win = { AUD: {}, GM: { LV: () => 352 } };
const ctx = vm.createContext({ window: win, console, Math, JSON, Object, Array, Set, Map, Number, String });
for (const f of ['js/audio/song.js', 'js/data/tl.js', 'js/data/fight.js', 'js/data/clips.js'])
  vm.runInContext(fs.readFileSync(path.join(proto, f), 'utf8'), ctx, { filename: f });
const S = win.SONG;
const tunes = {};
for (const [k, t] of Object.entries(S.TUNES)) tunes[k] = { root: t.root || 55, scale: t.scale, who: t.who, chords: t.chords, notes: t.notes };
const song = {
  beatsPerBar: 2, sampleRate: 48000, startOffsetSec: 0, source: 'protoF/js/audio/song.js (fallback gerado pelo unity-setup)',
  plan: S.PLAN, sections: S.SECTIONS.map(s => ({ id: s.id, name: s.name, b0: s.b0, b1: Math.min(s.b1, 100000) })),
  phraseTune: S.PHRASE_TUNE, tunes, notes: S.allNotes(0, 480), stems: []
};
fs.mkdirSync(out, { recursive: true });
const w = (n, o) => fs.writeFileSync(path.join(out, n), JSON.stringify(o, null, 1));
w('song.json', song); w('tl.json', win.TL); w('focus.json', win.FOCUS); w('fight.json', win.FIGHT); w('clips.json', win.CLIPS);
console.log('ok', Object.keys(tunes).length, 'tunes', song.notes.length, 'notes', (win.CLIPS || []).length, 'clips');
