#!/usr/bin/env python3
"""Maps test results to debug-checklist rows.
Usage:  dotnet test --logger "trx;LogFileName=results.trx"   then   python3 checklist-map.py
Prints, for every HPF row a test is tagged with, how many of its tests passed and failed."""
import glob, os, re, sys, xml.etree.ElementTree as ET
here = os.path.dirname(os.path.abspath(__file__))
tags = {}   # "Class.Method" -> [HPF ids]
for f in glob.glob(os.path.join(here, "Tests", "*.cs")):
    src = open(f, encoding="utf-8").read()
    cls = None
    pending = []
    for line in src.splitlines():
        m = re.match(r"\s*public class (\w+)", line)
        if m: cls = m.group(1); pending = []; continue
        pending += re.findall(r'Trait\("HPF",\s*"(HPF-\d+)"\)', line)
        m = re.match(r"\s*public (?:async )?\w+ (\w+)\(", line)
        if m and cls and pending:
            tags[f"{cls}.{m.group(1)}"] = pending; pending = []
trx = sorted(glob.glob(os.path.join(here, "TestResults", "*.trx")), key=os.path.getmtime)
if not trx: sys.exit("No results yet: run  dotnet test --logger \"trx;LogFileName=results.trx\"")
root = ET.parse(trx[-1]).getroot(); ns = root.tag.split("}")[0] + "}"
rows = {}
for r in root.iter(ns + "UnitTestResult"):
    name = r.get("testName").split("(")[0]          # drop theory arguments
    key = ".".join(name.split(".")[-2:])
    for hpf in tags.get(key, []):
        p, f = rows.get(hpf, (0, 0))
        rows[hpf] = (p + (r.get("outcome") == "Passed"), f + (r.get("outcome") != "Passed"))
for hpf in sorted(rows):
    p, f = rows[hpf]
    print(f"{hpf}\t{'PASS' if f == 0 else 'FAIL'}\t{p} passed, {f} failed")
