# Premix dos stems para o build WebGL: mono, 32 kHz, 7 stems (memoria do navegador decodifica tudo em float32).
import sys, numpy as np, soundfile as sf
from scipy.signal import resample_poly
src = sys.argv[1]; dst = sys.argv[2]; write = len(sys.argv) > 3 and sys.argv[3] == 'write'
groups = {
  'alfaias': ['alfaias', 'boi', 'apitoBanda', 'fx', 'amb'],
  'base': ['caixas', 'base', 'coro'],
  'guia': ['guia'], 'agbe': ['agbe'], 'gongue': ['gongue'], 'sanfona8va': ['sanfona8va'],
  'baqueVirado': ['baqueVirado', 'coroFever'],
}
info = sf.info(f'{src}/MUS_alfaias.wav'); print(info.samplerate, info.channels, info.subtype, info.frames)
for gid, ids in groups.items():
    acc = None
    for i in ids:
        x, sr = sf.read(f'{src}/MUS_{i}.wav', dtype='float32', always_2d=True)
        m = x.mean(axis=1)
        acc = m if acc is None else acc + m
    pk = float(np.max(np.abs(acc)))
    y = resample_poly(acc, 2, 3).astype(np.float32)  # 48k -> 32k
    pk2 = float(np.max(np.abs(y)))
    print(f'{gid:12s} peak48={20*np.log10(pk):6.2f} dB peak32={20*np.log10(pk2):6.2f} dB len={len(y)/32000:.2f}s')
    if write:
        if pk2 >= 0.999: print('  CLIP! scaling', gid); y = y * (0.999 / pk2)
        sf.write(f'{dst}/MUSW_{gid}.wav', y, 32000, subtype='PCM_16')
