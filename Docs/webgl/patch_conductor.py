# Aplica na COPIA do projeto (e proposto ao unity-setup): no WebGL a latencia de saida vem do AudioContext.
import sys
p = sys.argv[1]
s = open(p, encoding='utf-8', newline='').read()
nl = '\r\n' if '\r\n' in s else '\n'
old = """        double RecomputeLatency()
        {
"""
new = """        double RecomputeLatency()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            double web = WebAudioBridge.OutputLatency();   // baseLatency + outputLatency do AudioContext (o buffer do FMOD falso nao diz nada)
            if (web >= 0) return web;
#endif
"""
if 'WebAudioBridge.OutputLatency' in s:
    print('ja aplicado'); sys.exit(0)
old = old.replace('\n', nl); new = new.replace('\n', nl)
assert s.count(old) == 1, 'RecomputeLatency mudou'
s = s.replace(old, new)
open(p, 'w', encoding='utf-8', newline='').write(s)
print('ok')
