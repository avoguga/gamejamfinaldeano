# Premix dos stems para o build WebGL: mono, 32 kHz, 7 stems (o navegador decodifica tudo em float32).
# uso (em Assets/_Project/Audio): python ../../../Docs/webgl/premix.py Music/Stems Web write
# - ganho por grupo (AUDIO, 11/12/2026: o downmix mono deixava o web 0,1-1,0 dB abaixo do Windows; makeup do limitador fica 9 dB)
# - silencio do FIM sai (cada segundo custa memoria); o comeco fica (o stem e agendado pelo inicio)
# - duracoes distintas (>= 0,25 s): o index.html reconhece cada stem pela duracao do m4a e decodifica a taxa de DECODE_RATE
import json, os, sys, numpy as np, soundfile as sf
from scipy.signal import resample_poly
src = sys.argv[1]; dst = sys.argv[2]; write = len(sys.argv) > 3 and sys.argv[3] == 'write'
groups = {
  'alfaias': ['alfaias', 'boi', 'apitoBanda', 'fx', 'amb'],
  'base': ['caixas', 'base', 'coro'],
  'guia': ['guia'], 'agbe': ['agbe'], 'gongue': ['gongue'], 'sanfona8va': ['sanfona8va'],
  'baqueVirado': ['baqueVirado', 'coroFever'],
}
GAIN_DB = {'alfaias': 0.5, 'base': 0.9, 'guia': 0.4, 'agbe': 1.4, 'gongue': 0.2, 'sanfona8va': 0.6, 'baqueVirado': 0.7}
# taxa em que o navegador decodifica (AUDIO: agbe e o grupo base - ganza, palmas, caixas - perdem conteudo abaixo de 32 kHz)
DECODE_RATE = {'base': 32000, 'agbe': 32000}
DEFAULT_RATE = 24000
SR = 32000
info = sf.info(f'{src}/MUS_alfaias.wav'); print(info.samplerate, info.channels, info.subtype, info.frames)
used = []   # duracoes ja usadas (s)
manifest = []
for gid, ids in groups.items():
    acc = None
    for i in ids:
        x, sr = sf.read(f'{src}/MUS_{i}.wav', dtype='float32', always_2d=True)
        m = x.mean(axis=1)
        acc = m if acc is None else acc + m
    y = resample_poly(acc, 2, 3).astype(np.float32) * (10 ** (GAIN_DB[gid] / 20))  # 48k -> 32k, + ganho do grupo
    pk = float(np.max(np.abs(y)))
    nz = np.nonzero(np.abs(y) > 10 ** (-70 / 20))[0]
    end = min(len(y), (nz[-1] + 1 if len(nz) else 0) + SR)
    if end < len(y) - SR: y = y[:end]
    while any(abs(len(y) / SR - u) < 0.25 for u in used):   # duracao unica: acrescenta 0,3 s de silencio
        y = np.concatenate([y, np.zeros(int(0.3 * SR), np.float32)])
    used.append(len(y) / SR)
    rate = DECODE_RATE.get(gid, DEFAULT_RATE)
    manifest.append({'id': gid, 'dur': round(len(y) / SR, 4), 'rate': rate})
    print(f'{gid:12s} +{GAIN_DB[gid]:.1f} dB pico={20*np.log10(pk):6.2f} dBFS dur={len(y)/SR:.3f}s decode={rate} Hz')
    if write:
        if pk >= 0.999: print('  CLIP! scaling', gid); y = y * (0.999 / pk)
        sf.write(f'{dst}/MUSW_{gid}.wav', y, SR, subtype='PCM_16')
if write:
    mf = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'web_stems.json')   # lido pelo post.py (vai para o index.html)
    json.dump(manifest, open(mf, 'w'), indent=1)
    print('manifesto:', mf)
