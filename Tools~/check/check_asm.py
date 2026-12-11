# Uso: python Tools~/check/check_asm.py LevantaBoi.Gameplay [LevantaBoi.Editor ...]   (sem argumento: todas as LevantaBoi.*)
# Checagem offline (sem abrir a Unity) de assemblies INTEIRAS: le os .csproj que a Unity gera na raiz do projeto
# (arquivos, defines, referencias), compila antes as dependencias LevantaBoi.* da arvore atual e roda o csc da propria
# Unity via dotnet. Sai com codigo 1 se houver erro. Os .csproj so mudam quando a Unity regenera: arquivo .cs NOVO numa
# pasta ja existente entra pelo glob da pasta (ver FOLDER_GLOB abaixo).
import os, re, subprocess, sys, tempfile, glob

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
EDITOR = 'C:/Program Files/Unity/Hub/Editor/6000.3.21f1/Editor/Data'
CSC = EDITOR + '/DotNetSdkRoslyn/csc.dll'
OUT = os.path.join(tempfile.gettempdir(), 'lb_check_asm')
FOLDER_GLOB = True   # inclui tambem .cs novos das mesmas pastas (a Unity ainda nao regenerou o .csproj)
os.makedirs(OUT, exist_ok=True)
done = {}

def proj(asm):
    p = os.path.join(ROOT, asm + '.csproj')
    if not os.path.exists(p): sys.exit('sem %s.csproj (abra a Unity uma vez para gerar)' % asm)
    return open(p, encoding='utf-8').read()

def check(asm, quiet=False):
    if asm in done: return done[asm]
    s = proj(asm)
    deps = re.findall(r'<ProjectReference Include="([^"]+)\.csproj"', s)
    refs = []
    for d in deps:
        ok, dll = check(d, True)
        if not ok: print('  (dependencia %s com erro)' % d)
        refs.append(dll)
    files = [f.replace('\\', '/') for f in re.findall(r'<Compile Include="([^"]+)"', s)]
    if FOLDER_GLOB:
        dirs = {os.path.dirname(f) for f in files}
        for d in dirs:
            for f in glob.glob(os.path.join(ROOT, d, '*.cs')):
                r = os.path.relpath(f, ROOT).replace('\\', '/')
                if r not in files: files.append(r)
    files = [f for f in files if os.path.exists(os.path.join(ROOT, f))]   # arquivo apagado/movido desde a ultima geracao
    defs = re.search(r'<DefineConstants>([^<]*)', s).group(1)
    lang = (re.search(r'<LangVersion>([^<]*)', s) or [None, '9.0'])[1]
    unsafe = 'AllowUnsafeBlocks>True' in s
    hints = [h if os.path.isabs(h) else os.path.join(ROOT, h) for h in re.findall(r'<HintPath>([^<]+)</HintPath>', s)]
    dll = os.path.join(OUT, asm + '.dll')
    rsp = os.path.join(OUT, asm + '.rsp')
    with open(rsp, 'w', encoding='utf-8') as f:
        f.write('-target:library -nologo -nowarn:CS0618,CS0414,CS0649,CS0169,CS0067 -langversion:%s -out:"%s"\n' % (lang, dll))
        f.write('-define:%s\n' % defs)
        if unsafe: f.write('-unsafe\n')
        for h in hints + refs: f.write('-r:"%s"\n' % h.replace('\\', '/'))
        for x in files: f.write('"%s"\n' % os.path.join(ROOT, x).replace('\\', '/'))
    r = subprocess.run(['dotnet', CSC, '@' + rsp], capture_output=True, text=True)
    errs = [l for l in r.stdout.splitlines() if ': error ' in l]
    ok = not errs
    if not quiet or not ok:
        print('%s: %s (%d arquivos)' % (asm, 'OK' if ok else '%d ERRO(S)' % len(errs), len(files)))
        for l in errs[:30]: print('  ' + l.replace(ROOT.replace('\\', '/') + '/', '').replace(ROOT + '\\', ''))
    done[asm] = (ok, dll)
    return done[asm]

if __name__ == '__main__':
    names = sys.argv[1:] or sorted(os.path.basename(p)[:-7] for p in glob.glob(os.path.join(ROOT, 'LevantaBoi.*.csproj')))
    bad = [n for n in names if not check(n)[0]]
    print('RESUMO: ' + ('tudo compila' if not bad else 'com erro: ' + ', '.join(bad)) + ' (%s)' % ', '.join(n.replace('LevantaBoi.', '') for n in names))
    sys.exit(1 if bad else 0)
