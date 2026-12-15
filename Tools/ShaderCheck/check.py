import re, subprocess, sys, os, itertools, tempfile
INC = os.path.join(os.path.dirname(__file__), "inc")

def passes(shader_path):
    src = open(shader_path).read()
    incl = "\n".join(re.findall(r"HLSLINCLUDE(.*?)ENDHLSL", src, re.S))
    for m in re.finditer(r'Name\s+"([^"]+)".*?HLSLPROGRAM(.*?)ENDHLSL', src, re.S):
        yield m.group(1), incl + "\n" + m.group(2)

def compile_pass(name, code, shader_dir, keywords, label):
    vert = re.search(r"#pragma\s+vertex\s+(\w+)", code).group(1)
    frag = re.search(r"#pragma\s+fragment\s+(\w+)", code).group(1)
    body = re.sub(r"#include_with_pragmas", "#include", code)
    body = "\n".join(l for l in body.split("\n") if not l.strip().startswith("#pragma"))
    ok = True
    for stage, entry, sdef in (("vert", vert, "SHADER_STAGE_VERTEX"), ("frag", frag, "SHADER_STAGE_FRAGMENT")):
        with tempfile.NamedTemporaryFile("w", suffix=".hlsl", dir=shader_dir, delete=False) as f:
            f.write(body); tmp = f.name
        args = ["glslangValidator", "-D", "-V", "-S", stage, "-e", entry, "-I" + INC, "-I" + shader_dir,
                "-DSHADER_API_VULKAN", "-DUNITY_VERSION=60000300", "-DSHADER_TARGET=45", "-D" + sdef,
                "-DUNITY_COLORSPACE_GAMMA=0", "-DINTRINSIC_WAVEREADFIRSTLANE", "-o", os.devnull, tmp] + ["-D" + k + "=1" for k in keywords]
        r = subprocess.run(args, capture_output=True, text=True)
        os.unlink(tmp)
        out = (r.stdout + r.stderr).strip()
        errs = [l for l in out.split("\n") if "ERROR" in l]
        if r.returncode != 0 or errs:
            ok = False
            print(f"FAIL [{label}] pass '{name}' {stage} ({entry}) keywords={keywords}")
            for l in errs[:12]: print("   ", l.replace(tmp, "<pass>"))
    if ok: print(f"ok   [{label}] pass '{name}' keywords={keywords}")
    return ok

if __name__ == "__main__":
    path = sys.argv[1]
    variants = [v.split(",") if v else [] for v in sys.argv[2:]] or [[]]
    allok = True
    for name, code in passes(path):
        for kw in variants:
            allok &= compile_pass(name, code, os.path.dirname(os.path.abspath(path)), kw, os.path.basename(path))
    sys.exit(0 if allok else 1)
