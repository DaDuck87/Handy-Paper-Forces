#!/usr/bin/env python3
"""Makes the release zip and release-files.txt (the list of files "Check for updates" uses to download only what changed).

    python3 installer/make_release.py <publish folder> <previous release zip> <new zip>

Commit release-files.txt with the release, before the tag is made. Without a matching list, updates still work but
download the whole zip."""
import hashlib, pathlib, sys, time, zipfile

publish, previous, out = map(pathlib.Path, sys.argv[1:])
files = sorted(p for p in publish.rglob("*") if p.is_file())
if not any(p.name == "MettleShopManager.dll" for p in files):
    sys.exit("Publish the program as separate files first (see README).")

with zipfile.ZipFile(previous) as old:
    before = {i.filename: (hashlib.sha256(old.read(i)).hexdigest(), i.date_time) for i in old.infolist()}

rows = []
for p in files:
    data = p.read_bytes()
    name, sha = p.relative_to(publish).as_posix(), hashlib.sha256(data).hexdigest()
    same = before.get(name, ("",))[0] == sha
    # An unchanged file keeps the date it had, so that the updater needn't read it to see that it is the same.
    date = before[name][1] if same else time.localtime(p.stat().st_mtime)[:6]
    rows.append((same, name, sha, date, data))
rows.sort(key=lambda r: r[:2])  # what changed goes together at the start: fewer parts to download

with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for _, name, _, date, data in rows:
        info = zipfile.ZipInfo(name, date)
        info.compress_type = zipfile.ZIP_DEFLATED
        z.writestr(info, data)

lines = [f"{hashlib.sha256(out.read_bytes()).hexdigest()}  {out.name}"] + [f"{sha}  {name}" for _, name, sha, _, _ in rows]
(pathlib.Path(__file__).parent.parent / "release-files.txt").write_text("\n".join(lines) + "\n", newline="\n")
changed = [r for r in rows if not r[0]]
print(f"{len(rows)} files, {len(changed)} changed: " + ", ".join(r[1] for r in changed[:12]) + (" ..." if len(changed) > 12 else ""))
