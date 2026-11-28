import re,glob,sys
tag=sys.argv[1]
x=open(f"artifacts/cc13_{tag}.xml",encoding="utf-8",errors="ignore").read()
print(re.search(r'<test-run[^>]*',x).group(0)[:200])
for m in re.finditer(r'<test-case[^>]*result="Failed".*?<message><!\[CDATA\[(.*?)\]\]>',x,flags=re.S):
    print("-",m.group(1).replace("\n"," ")[:200])
for f in sorted(glob.glob("artifacts/mock_*_filmstrip_work/motion_report.txt")):
    t=open(f,encoding="utf-8",errors="ignore").read().split("\n")
    print(t[0])
    for l in t[1:]:
        if "Avatar3DFigure" in l or "PackObjectV2_1" in l: print("   ",l[:360])
