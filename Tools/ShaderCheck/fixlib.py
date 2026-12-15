# Iteratively comments out duplicate 'half' overloads that glslang rejects (it maps half/min16float to float).
# Operates ONLY on the scratch copy of the URP library under ./inc – never on project files.
import re, subprocess, sys, os
shader = sys.argv[1]; kw = sys.argv[2:]
for it in range(200):
    r = subprocess.run(["python3", "check.py", shader] + kw, capture_output=True, text=True, cwd=os.path.dirname(__file__))
    m = re.search(r"ERROR: (\S+/inc/Packages/com\.unity\.render-pipelines\.(?:core|universal)/\S+\.hlsl):(\d+): '(\w+)' : function already has a body", r.stdout)
    if not m:
        print(r.stdout[:3000]); break
    path, line, fn = m.group(1), int(m.group(2)), m.group(3)
    src = open(path).read().split('\n')
    # locate the half/real overload nearest to the reported line
    start = None
    cands = [i for i in range(max(0, line - 150), min(len(src), line + 150))
             if re.search(r'\b' + fn + r'\s*\(', src[i]) and re.search(r'\b(half|real|min16float)\w*\b', src[i])
             and not src[i].lstrip().startswith('//') and not src[i].rstrip().endswith(';')]
    if cands:
        start = min(cands, key=lambda i: abs(i - (line - 1)))
    if start is None:
        print("cannot locate", path, line, fn); break
    # remove until matching closing brace
    depth = 0; end = start; seen = False
    for j in range(start, len(src)):
        depth += src[j].count('{') - src[j].count('}')
        if '{' in src[j]: seen = True
        if seen and depth <= 0: end = j; break
    for j in range(start, end + 1): src[j] = '// [glslang-check removed] ' + src[j]
    open(path, 'w').write('\n'.join(src))
    print("removed", fn, "at", os.path.basename(path), start + 1)
