import sys,re,os
P,D,asm,src=sys.argv[1],sys.argv[2],sys.argv[3],sys.argv[4]
s=open(os.path.join(P,asm+'.csproj'),encoding='utf8').read()
s=re.sub(r'<Compile Include="[^"]*" />\s*','',s)
files=''.join(f'    <Compile Include="{P}/{src}/{f}" />\n' for f in sorted(os.listdir(P+'/'+src)) if f.endswith('.cs'))
s=s.replace('<ItemGroup>','<ItemGroup>\n'+files,1)
s=re.sub(r'<HintPath>(?![A-Za-z]:)([^<]*)</HintPath>',lambda m:'<HintPath>'+P+'/'+m.group(1)+'</HintPath>',s)
s=re.sub(r'<ProjectReference Include="(LevantaBoi\.[\w.]+)\.csproj"\s*/>',lambda m:f'<Reference Include="{m.group(1)}"><HintPath>{P}/Library/ScriptAssemblies/{m.group(1)}.dll</HintPath></Reference>',s)
s=re.sub(r'<ProjectReference Include="(LevantaBoi\.[\w.]+)\.csproj">.*?</ProjectReference>',lambda m:f'<Reference Include="{m.group(1)}"><HintPath>{P}/Library/ScriptAssemblies/{m.group(1)}.dll</HintPath></Reference>',s,flags=re.S)
open(os.path.join(D,asm+'_check.csproj'),'w',encoding='utf8').write(s)
print(s.count('Compile Include'), s.count('ProjectReference'))
