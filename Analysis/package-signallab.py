"""Package only distributable files. Never include local exports or personal projects."""
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

root = Path(__file__).resolve().parent.parent
release = root / "SignalLab"
files = (
    "SignalLab.exe", "demo.csv", "时间分列示例.csv", "空格分隔示例.txt",
    "巡航分析示例.csvproj", "demo.json", "自由视图示例.json",
    "游标标注示例.json", "使用说明.txt", "函数示例.txt",
)
out = root / "SignalLab-Windows-x64.zip"
temp = out.with_suffix(".zip.part")
try:
    with ZipFile(temp, "w", ZIP_DEFLATED) as archive:
        for name in files:
            source = release / name
            if name != "SignalLab.exe" and source.read_bytes() != (root / "Analysis" / "Resources" / name).read_bytes():
                raise ValueError(f"Release asset differs from bundled source: {name}")
            archive.write(source, f"SignalLab/{name}")
    with ZipFile(temp) as archive:
        for name in files:
            if archive.read(f"SignalLab/{name}") != (release / name).read_bytes():
                raise ValueError(f"Verification failed: {name}")
    temp.replace(out)
finally:
    if temp.exists():
        temp.unlink()
print(f"{out.name} ({len(files)} files)")
