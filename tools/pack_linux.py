import sys
import tarfile

program, out = sys.argv[1:]
with tarfile.open(out, "w:gz") as tar:
    info = tar.gettarinfo(program, "n-blox/n-blox")
    info.mode = 0o755
    info.uid = info.gid = 0
    info.uname = info.gname = ""
    with open(program, "rb") as f:
        tar.addfile(info, f)
print("Built", out)