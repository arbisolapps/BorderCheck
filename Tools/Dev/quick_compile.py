"""Compile a Unity-generated csproj with the Roslyn compiler bundled in the Unity editor, without the editor.

Usage: python Tools/Dev/quick_compile.py <project root> <csproj name> [<csproj name> ...]
Each csproj is compiled to a scratch folder; later ones reference the earlier outputs (e.g. Assembly-CSharp before
Assembly-CSharp-Editor). Compile items are re-scanned from disk under Assets/_Project so new files are included.
"""
import glob, os, re, subprocess, sys, tempfile

# Unity editor folder: set UNITY_EDITOR_DIR on a PC where the editor is installed elsewhere.
EDITOR = os.environ.get("UNITY_EDITOR_DIR", r"D:\Unity\Editors\6000.7.0f1\Editor")
DOTNET = os.path.join(EDITOR, "Data", "DotNetSdk", "dotnet.exe")
CSC = sorted(glob.glob(os.path.join(EDITOR, "Data", "DotNetSdk", "sdk", "*", "Roslyn", "bincore", "csc.dll")))[-1]

root = sys.argv[1]
out_dir = os.path.join(tempfile.gettempdir(), "bc_quick_compile")
os.makedirs(out_dir, exist_ok=True)
built = {}
failed = False
for name in sys.argv[2:]:
    text = open(os.path.join(root, name + ".csproj"), encoding="utf-8").read()
    files = [os.path.join(root, f) for f in re.findall(r'<Compile Include="([^"]+)"', text)]
    # Pick up new .cs files the csproj does not list yet, in the same folders.
    folders = {os.path.dirname(f) for f in files if "_Project" in f}
    for folder in folders:
        if os.path.isdir(folder):
            for fn in os.listdir(folder):
                p = os.path.join(folder, fn)
                if fn.endswith(".cs") and p not in files:
                    files.append(p)
    files = [f for f in files if os.path.exists(f)]
    refs = re.findall(r"<HintPath>([^<]+)</HintPath>", text)
    for proj in re.findall(r'<ProjectReference Include="([^"]+)\.csproj"', text):
        base = os.path.basename(proj)
        refs.append(built.get(base, os.path.join(root, "Library", "ScriptAssemblies", base + ".dll")))
    refs = [r for r in refs if os.path.exists(r)]
    defines = re.search(r"<DefineConstants>([^<]*)", text).group(1)
    lang = re.search(r"<LangVersion>([^<]*)", text).group(1)
    unsafe = "<AllowUnsafeBlocks>True" in text
    out = os.path.join(out_dir, name + ".dll")
    rsp = os.path.join(out_dir, name + ".rsp")
    with open(rsp, "w", encoding="utf-8") as f:
        f.write("-nologo -target:library -nostdlib -nowarn:0169,0649,0414,1701,1702,0618,0067\n")
        f.write(f"-langversion:{lang} -define:{defines} -out:\"{out}\"\n")
        if unsafe:
            f.write("-unsafe\n")
        for r in refs:
            f.write(f"-r:\"{r}\"\n")
        for s in files:
            f.write(f"\"{s}\"\n")
    res = subprocess.run([DOTNET, CSC, "@" + rsp], capture_output=True, text=True)
    errors = [l for l in res.stdout.splitlines() if ": error " in l]
    warns = [l for l in res.stdout.splitlines() if ": warning " in l and "_Project" in l]
    print(f"{name}: {len(files)} files, {'OK' if res.returncode == 0 else 'FAILED'}, {len(errors)} errors, {len(warns)} project warnings")
    for l in errors[:40] + warns[:15]:
        print("  " + l.replace(root, ""))
    if res.returncode != 0:
        failed = True
        break
    built[name] = out
sys.exit(1 if failed else 0)
