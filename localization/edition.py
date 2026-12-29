"""Offline checks and edition export. Run with Python 3.10+ from the governed workspace."""
import argparse
import csv
import hashlib
import json
import re
import unicodedata
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parent
APP = ROOT.parent / "opcgpro-vue/src/l12/i18n"
CATALOG = ROOT.parent / "服务端WebSocket/TwelveLegions/Data"
LANGS = ("zh", "en", "ja")
LINK = re.compile(r"{#([A-Z0-9-]+)}")
TYPES = dict(legion="军团", tactic="主动战术", master="主宰", divinity="主城",
             rune="士气卡", artifact="圣物", destruction="天灾", token="衍生卡", trial="试炼卡")
FACTIONS = dict(olympus="奥林匹斯", tianting="天廷", taiyangcheng="太阳城", gaotianyuan="高天原",
                asgard="阿斯加德", otherworld="彼界", universal="通用")
GROUPS = {"陵墓": ("Tomb", "墓所"), "卡诺匹斯": ("Canopic", "カノプス"),
          "卡诺匹斯罐": ("Canopic Jar", "カノプスの壺")}
ASCEND = {"S02-0501": "S02-0502", "S02-0503": "S02-0504", "S02-0505": "S02-0506",
          "S02-0507": "S02-0508", "ST05-01": "S02-0512"}
FAQ = {"S01-0115":22, "S01-DS03":25, "S02-0102":27, "S02-01S1":28, "S02-0306":29,
       "S01-DS08":40, "S01-02M2":48, "S01-DS02":51, **dict.fromkeys(ASCEND, 44)}


def check(test, msg):
    if not test:
        raise ValueError(msg)


def unique(pairs):
    result = {}
    for k, v in pairs:
        check(k not in result, f"duplicate {k}")
        result[k] = v
    return result


def read(file):
    return json.loads(file.read_text(encoding="utf-8-sig"), object_pairs_hook=unique)


def clean(value, lang, id):
    check(value and value.strip() == value, f"{id} {lang}: whitespace or empty")
    check(all(c == "\n" or not unicodedata.category(c).startswith("C") for c in value),
          f"{id} {lang}: invisible character")
    if lang == "en":
        check(not re.search("[\u3000-\u9fff]", value), f"{id} {lang}: script leak")
    for a, b in ["()", "[]", "（）", "【】", "「」", "〈〉", "{}"]:
        check(value.count(a) == value.count(b), f"{id} {lang}: {a}{b}")


def plain(s):
    return re.sub("[ ·]", "", s)


def validate(folder):
    meta = read(ROOT / "names.json")
    names = unique((n["id"], n) for n in meta["names"])
    terms = read(ROOT / "glossary.json")
    sources = read(ROOT / "sources.json")
    cards = read(APP / "cards.json")
    labels = read(APP / "labels.json")
    data = unique((c["id"], c) for p in sorted(CATALOG.glob("cards.*.json")) for c in read(p))
    check(data.keys() == cards.keys() == names.keys(), "card ID mismatch")
    check(sorted(n["row"] for n in names.values() if "row" in n) == list(range(2, 320)), "name rows")
    check([t["row"] for t in terms if "row" in t] == list(range(2, 222)), "term rows")
    check(meta["sha256"] == sources[1]["sha256"], "name workbook hash")
    if folder:
        for s in sources:
            file = folder / s["file"]
            check(hashlib.sha256(file.read_bytes()).hexdigest() == s["sha256"], str(file))
    # Product terminology wins over legacy storage aliases and workbook drafts.
    visible = [cards, labels, [[t[l] for l in LANGS] for t in terms]]
    check(not re.search(r"中立|\b(?:Neutral|Universal)\b", json.dumps(visible, ensure_ascii=False), re.I),
          "unapproved category in localized copy")
    check(labels["通用"] == ["General", "共通"], "general labels")
    check(cards["S01-00C1"]["en"][0] == "Cost Card: General", "general Cost Card")
    for lang, term in [("zh","通用"),("en","General"),("ja","共通")]:
        check(cards["S02-0008"][lang][1].count(term) == 2, f"general scope {lang}")
    for i, t in enumerate(terms):
        for lang in LANGS:
            clean(t[lang], lang, i + 2)
    by_name = {plain(c["nameZh"]): k for k, c in data.items()}
    by_name["智慧法典"] = "S01-0224"
    for group, translations in GROUPS.items():
        expected = {k for k, c in data.items() if group in c["nameZh"]}
        for lang, title in zip(("en", "ja"), translations):
            actual = {k for k, c in cards.items() if title in c[lang][0]}
            check(expected == actual, f"{group} {lang}: {expected ^ actual}")
    rows = []
    for key, row in cards.items():
        src, n = data[key], names[key]
        zh = src["effect"]
        check(row["zh"] == [src["nameZh"], zh], f"stale source {key}")
        check(set(row) == set(LANGS), key)
        expected = set()
        groups = set()
        for title in re.findall(r"<(.*?)>", zh):
            if title in GROUPS:
                groups.add(title)
            elif title not in {"主动战术", "反击战术", "战术", "圣物"}:
                expected.add(by_name[plain(title)])
        if "【雷神索尔】" in zh:
            expected.add("S02-03M1")
        for lang in LANGS:
            title, effect = row[lang]
            check(title == n[lang], f"name mismatch {key} {lang}")
            clean(title, lang, key)
            if "inherit" in n:
                check(title == cards[n["inherit"]][lang][0], f"inheritance {key}")
            if lang == "zh":
                continue
            clean(effect, lang, key)
            refs = set(LINK.findall(effect))
            check(not re.search(r"[{}]|\\n", LINK.sub("", effect)), f"placeholder {key}")
            allowed = {key} if key in {"S03-01M1", "S01-01M1"} else set()
            check(refs - allowed == expected - allowed, f"reference {key} {lang} {refs ^ expected}")
            for g in groups:
                check(GROUPS[g][lang == "ja"] in effect, f"group {g} {key}")
            if key in ASCEND:
                base = cards[ASCEND[key]][lang][0]
                check(title == base + (", Ascendant" if lang == "en" else "・昇格"), key)
            check_numbers(key, lang, zh, effect)
        kind = "反击战术" if src.get("isCounterTactic") else TYPES[src["cardType"]]
        faction = FACTIONS[src["faction"]]
        tags = list(dict.fromkeys([faction, kind, *src.get("traits", []), src.get("profession")]))
        tags = list(dict.fromkeys("通用" if t == "中立" else t for t in tags if t))
        check(set(tags) <= labels.keys(), f"labels {key} {set(tags) - labels.keys()}")
        metrics = {label:src[k] for k,label in (("cost","费用"),("hp","血量"),("troops","兵力"),
                   ("disasterLevel","天灾等级"),("trialValue","试炼值")) if src.get(k) is not None}
        rows.append(dict(**n, text={l:row[l][1] for l in LANGS}, tags=tags, metrics=metrics,
                         faction=faction, kind=kind, refs=sorted(expected), groups=sorted(groups),
                         faq=FAQ.get(key), base=ASCEND.get(key)))
    for r in rows:
        if r["id"] == "S01-DS03":
            r["live"] = {"zh": r["text"]["zh"].replace("后排无法放置军团。","军团无法放置和位移至后排。")}
            check(r["live"]["zh"] != r["text"]["zh"], "reconcile FAQ 25")
    return dict(rows=rows, terms=terms, labels=labels, sources=sources)


def check_numbers(key, lang, zh, effect):
    # Only compare explicit values after masking IDs. English "once" and Japanese
    # counters are grammatical. Store the reviewed nonliteral cases separately.
    def nums(s):
        return Counter(re.findall(r"\d+", LINK.sub("", s)))
    src, dst = nums(zh), nums(effect)
    if lang == "en":
        dst["1"] += len(re.findall(r"\bonce\b", effect, re.I))
        if "no Cost Cards" in effect or "no Divine Power" in effect:
            dst["0"] += 1
    elif key == "S01-DS05" and "中央の2列" in effect:
        dst["2"] -= 1
    elif key == "S01-01D1" and "2枚以上" in effect:
        dst["2"] -= 1
        dst["1"] += 1
    elif key == "S01-02M2" and "2人対戦" in effect:
        dst["2"] -= 1
    delta = (src - dst, dst - src)
    # Reviewed counters ("the next card", Japanese 1枚/1個, etc.). New
    # differences in either direction must be reviewed, including singletons.
    exceptions = {
        "en": {
            -1: "S01-0018 S02-0006 ST05-06",
            1: ("S01-0012 S01-0103 S01-0112 S01-01M1 S01-0204 S01-0211 S01-0218 S01-0222 "
                "S01-0302 S01-0320 S01-03M1 S01-04D1 S01-04M2 S01-DS09 S02-0017 S02-0102 "
                "S02-0103 S02-0106 S02-01S1 S02-0202 S02-0204 S02-0304 S02-0307 S02-0403 "
                "S02-0405 S02-0509 S02-0513 S02-0520 S02-05D1 S02-0605 S02-0607 S02-0608 "
                "S02-0616 S02-0622 S02-06D1 S02-DS06 ST01-06 ST03-05 ST03-07 ST04-05 ST06-M1"),
            2: "S01-0111 S02-02M1 S02-04M1",
            3: "S02-0012",
        },
        "ja": {
            -2: "S01-DS01 S01-DS04 S02-0006",
            -1: ("S01-0005 S01-0007 S01-0017 S01-0117 S01-01M2 S01-0215 S01-0221 S01-03M2 "
                 "S01-0417 S01-DS05 S02-0016 S02-0404 S02-0501 S02-0520 S02-05D1 S02-0602 "
                 "S02-0603 S02-0614 S02-06S1 S02-06S6 ST05-10 ST06-04 ST06-09 ST06-S1"),
            1: ("S01-0103 S01-0112 S02-0102 S02-0103 S02-0106 S02-0304 S02-0307 S02-0403 "
                "S02-0509 S02-0616 S02-06D1 ST03-05 ST03-07"),
            2: "S01-0111",
            3: "S02-0012",
        },
    }
    offset = next((n for n, ids in exceptions[lang].items() if key in ids.split()), 0)
    dst["1"] += offset
    check(src == dst, f"numbers {key} {lang}: {delta}")


def display(row, lang, index):
    raw = row.get("live", {}).get(lang, row["text"][lang])
    quotes = "“”" if lang == "en" else "「」"
    return LINK.sub(lambda m: quotes[0] + index[m[1]][lang] + quotes[1], raw)


def export(payload, out):
    rows, terms = payload["rows"], payload["terms"]
    index = {r["id"]: r for r in rows}
    out.mkdir(exist_ok=True, parents=True)
    template = (ROOT / "index.html").read_text(encoding="utf8")
    # Neither original private workbooks nor internal categories belong in the reader.
    public = {k:v for k,v in payload.items() if k != "sources"}
    public["rows"] = []
    for r in sorted(rows, key=lambda r: r.get("row", 9999)):
        entry = dict(r, changed="sourceEn" in r)
        if entry["id"] == "S01-00C1":
            entry.pop("sourceEn", None)
            entry.pop("previous", None)
        public["rows"].append(entry)
    text = json.dumps(public, ensure_ascii=False).replace("<", "\\u003c").replace("\u200c","")
    html = template.replace("__DATA__", text)
    (out / "L12.html").write_text(html, encoding="utf8", newline="\n")
    with (out / "cards.csv").open("w", newline="", encoding="utf-8-sig") as f:
        w = csv.writer(f)
        w.writerow(["卡号", "阵营", "类别", "中文", "English", "日本語", "中文效果", "English text", "日本語効果",
                    "卡名来源", "261127 行", "261127 原译", "261024 有变动的旧译", "引用卡号", "组名", "晋升基础",
                    "FAQ", "校译说明", "勘误前中文", "检查"])
        for r in rows:
            status = ("同名沿用 " + r["inherit"] if r.get("inherit") else "补译" if r.get("origin")
                      else "专家修订" if "sourceEn" in r else "原表")
            w.writerow([r["id"], r["faction"], r["kind"], *[r[l] for l in LANGS],
                        *[display(r, l, index) for l in LANGS], status, r.get("row"),
                        r.get("sourceEn", r["en"]) if "row" in r else None,
                        r.get("previous",{}).get("en"), " / ".join(r["refs"]), " / ".join(r["groups"]),
                        r["base"], r["faq"], " ".join(filter(None,[r.get("note"),r.get("review")])),
                        r["text"]["zh"] if r.get("live") else None, "三语齐备 · 原文及引用检查通过"])
    with (out / "terms.csv").open("w", newline="", encoding="utf-8-sig") as f:
        w = csv.writer(f)
        w.writerow(["来源行", "中文", "English", "日本語", "历史中文差异", "历史英文差异"])
        for t in terms:
            w.writerow([t.get("row","补充"), *[t[l] for l in LANGS], t.get("sourceZh"), t.get("sourceEn")])
    # Resolved strings usable without the reader or a placeholder parser.
    release = {r["id"]:{l:{"name":r[l], "effect":display(r, l, index)} for l in LANGS} for r in rows}
    (out / "L12.json").write_text(json.dumps(release, ensure_ascii=False, indent=2)+"\n", encoding="utf8", newline="\n")
    check(read(out / "L12.json") == release, "roundtrip")
    for file, size in [("cards.csv",len(rows)), ("terms.csv",len(terms))]:
        with (out / file).open(encoding="utf-8-sig", newline="") as f:
            entries = list(csv.reader(f))
            check(len(entries) == size + 1 and len(set(map(len,entries))) == 1, file)
            check(not any(c.startswith(("=", "+", "-", "@", "\t")) for row in entries for c in row), file)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--sources", type=Path)
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()
    result = validate(args.sources)
    if args.out:
        export(result, args.out)
    print("PASS", len(result["rows"]), "cards", len(result["terms"]), "terms",
          len(result["labels"]), "labels", len(result["sources"]), "source records")
