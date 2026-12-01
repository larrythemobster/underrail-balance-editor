"""Read-only discovery of candidate feat effect fields.

Inputs: local IL disassembly and original generated balance catalog. Output
contains local proprietary metadata; keep it outside the repository. A
candidate is not a verified gameplay mapping and must never be patched just
because its field name appears here.
"""
import argparse
import collections
import json
import re
from pathlib import Path

FIELD = re.compile(r"\bldsfld\s+(int32|float32|float64)\s+([a-zA-Z0-9_]+::[a-zA-Z0-9_]+)\s*$")
METHOD = re.compile(r"// end of method ([^: ]+)::(.+?)\s*$")
RVA = re.compile(r"// Method begins at RVA (0x[0-9a-fA-F]+)")
BUILD = "c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c"

def audit(il, catalog):
    if not catalog.get("ok") or catalog.get("suite") != "balance-catalog" or catalog.get("build", "").lower() != BUILD:
        raise ValueError("Expected original catalog for the supported build")
    feats = {f["id"]: f for f in catalog["feats"] if f["enabled"] and f["purchasable"]}
    consumers = collections.defaultdict(list)
    desc = {}
    fields = collections.Counter()
    rva = None
    with il.open(encoding="utf-8-sig", errors="replace") as src:
        for line in src:
            if match := RVA.search(line):
                rva = match[1]
            if match := FIELD.search(line):
                fields[(match[2], match[1])] += 1
            if match := METHOD.search(line):
                owner, method = match.groups()
                method = method.strip("'")
                if fields:
                    for (name, kind), count in fields.items():
                        consumers[name].append(dict(owner=owner, method=method, rva=rva, kind=kind, reads=count))
                if owner in feats and method == "at":
                    desc[owner] = list(fields)
                fields.clear()
                rva = None
    candidates = []
    for ident, feat in feats.items():
        entries = []
        for name, kind in desc.get(ident, []):
            reads = consumers[name]
            # Other description readers are useful to find shared values;
            # no claim that every remaining reader is a gameplay consumer.
            other = [r for r in reads if not (r["owner"] in feats and r["method"] == "at")]
            entries.append(dict(field=name, kind=kind, description_readers=len(reads)-len(other),
                                other_readers=other, candidate=bool(other)))
        candidates.append(dict(id=ident, name=feat["name"], fields=entries))
    return dict(build=BUILD, selectable=len(feats), with_description_fields=sum(bool(f["fields"]) for f in candidates),
                with_candidate_fields=sum(any(e["candidate"] for e in f["fields"]) for f in candidates),
                distinct_candidate_fields=len({e["field"] for f in candidates for e in f["fields"] if e["candidate"]}),
                feats=candidates)

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--il", type=Path, required=True)
    parser.add_argument("--catalog", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    repo = Path(__file__).resolve().parents[1]
    output = args.output.resolve()
    if output.is_relative_to(repo) and not (output.is_relative_to(repo / ".local") or output.is_relative_to(repo / "research" / "local")):
        parser.error("Store proprietary inspection output in .local, research/local or outside the repository")
    report = audit(args.il, json.loads(args.catalog.read_text(encoding="utf-8-sig")))
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps({k: v for k, v in report.items() if k != "feats"}, indent=2))

if __name__ == "__main__":
    main()
