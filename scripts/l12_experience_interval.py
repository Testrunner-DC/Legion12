"""Summarize one anonymized L12 experience capture or a same-process interval.

Input is a local JSON export with commit, since, at, bounds, timings and optional saves.
Only aggregate histogram keys and counters are emitted. Never difference peak samples.
"""
import argparse
import json
import re
from datetime import datetime
from pathlib import Path

BOUNDS = [16, 50, 100, 250, 350, 500, 1000, 1500, 3000, 5000]
COUNTERS = ("attempts", "allocatedBytes", "missingAllocation", "suffixCommits",
            "historyCorrectionCommits", "equalLengthHistoryCommits", "suffixBytesWritten")


def instant(value):
    stamp = datetime.fromisoformat(value.replace("Z", "+00:00"))
    if stamp.utcoffset() is None:
        raise ValueError("expected an explicit UTC offset")
    return stamp


def count(value):
    if type(value) is not int or value < 0:
        raise ValueError("expected a nonnegative integer counter")
    return value


def check(capture):
    if not re.fullmatch("[0-9a-f]{40}", capture["commit"]) or capture["bounds"] != BOUNDS:
        raise ValueError("commit or timing bounds mismatch")
    if instant(capture["at"]) < instant(capture["since"]):
        raise ValueError("capture precedes process start")
    for key, bins in capture["timings"].items():
        if not re.fullmatch(r"[A-Za-z]+(?:\.[A-Za-z]+){1,2}", key):
            raise ValueError("unexpected metric key")
        if not isinstance(bins, list) or len(bins) != len(BOUNDS) + 3:
            raise ValueError("unexpected histogram length")
        for value in bins:
            count(value)
        if not bins[-1] <= bins[-2] <= sum(bins[:-2]):
            raise ValueError("inconsistent failure counters; resample")


def bucket(bins, percent):
    n = sum(bins)
    if not n:
        return None
    cumulative = 0
    for index, size in enumerate(bins):
        cumulative += size
        if cumulative * 100 >= percent * n:
            return [BOUNDS[index - 1] if index else 0,
                    BOUNDS[index] if index < len(BOUNDS) else None]


CLIENT_STEPS = ("inputToSend", "inputToFeedbackFrame", "sendToAck", "ackHandler",
                "handlerToFrame", "frameToFree", "inputToFree")


def breakdown(rows):
    # Step samples are independent histograms. Missing observations do not
    # indicate zero delay. Never subtract percentiles or combine denominators.
    client = {}
    for step in CLIENT_STEPS:
        row = rows.get("client." + step)
        client[step] = None if row is None else {
            name: row[name] for name in ("samples", "atMost50", "over3000", "over5000",
                                        "failures", "timeouts", "p95Ms")
        }
    saves = {}
    for key, row in rows.items():
        if not key.startswith("save."):
            continue
        counters = row["saveCounters"]
        if not isinstance(counters, dict):
            saves[key] = counters
            continue
        n, slow = row["samples"], row["over5000"]
        if (counters["equalLengthHistoryCommits"] > counters["historyCorrectionCommits"]
                or max(counters["suffixCommits"], counters["historyCorrectionCommits"]) > n):
            saves[key] = "incomplete"
            continue
        # Each counter is a subset of attempts, not a disjoint partition.
        # Given only marginals we can bound, but cannot identify, slow commits.
        saves[key] = {}
        for name in ("historyCorrectionCommits", "equalLengthHistoryCommits", "suffixCommits"):
            k = counters[name]
            saves[key][name] = dict(commits=k, over5000Range=[max(0, k + slow - n), min(k, slow)])
    return {"client": client, "slowSaveBounds": saves}


def summarize(current, prior=None, *, include_breakdown=False):
    check(current)
    old = {}
    if prior is not None:
        check(prior)
        if (prior["commit"] != current["commit"] or prior["since"] != current["since"]
                or instant(prior["at"]) >= instant(current["at"])):
            raise ValueError("require the same commit, process start and strictly increasing captures")
        old = prior["timings"]
        if old.keys() - current["timings"].keys():
            raise ValueError("previously present metric disappeared")
    rows = {}
    for key, after in current["timings"].items():
        before = old.get(key, [0] * len(after))
        delta = [count(a - b) for a, b in zip(after, before)]
        bins = delta[:-2]
        total = sum(bins)
        if not delta[-1] <= delta[-2] <= total:
            raise ValueError("inconsistent interval; resample")
        if not total:
            continue
        row = dict(samples=total, over3000=sum(bins[-2:]), over5000=bins[-1],
                   failures=delta[-2], timeouts=delta[-1], p50Ms=bucket(bins, 50),
                   p95Ms=bucket(bins, 95), p99Ms=bucket(bins, 99))
        if include_breakdown and key.startswith("client."):
            row["atMost50"] = sum(bins[:2])
        rows[key] = row
        if not key.startswith("save."):
            continue
        entry = key.split(".")[1]
        a = current.get("saves", {}).get(entry, {})
        b = (prior or {}).get("saves", {}).get(entry, {})
        if not all(k in a and (k in b or (not b and key not in old)) for k in COUNTERS):
            row["saveCounters"] = "unavailable"
            continue
        diff = {k: count(count(a[k]) - count(b.get(k, 0))) for k in COUNTERS}
        # Snapshot reads can overlap a write. Do not report a partial average.
        if (diff["attempts"] != total or a["attempts"] != sum(after[:-2])
                or b.get("attempts", 0) != sum(before[:-2]) or diff["missingAllocation"]):
            row["saveCounters"] = "incomplete"
            continue
        row["saveCounters"] = diff
        row["meanAllocatedMiB"] = round(diff["allocatedBytes"] / total / 2**20, 2)
    result = {"from": prior["at"] if prior else current["since"], "to": current["at"],
              "commit": current["commit"], "rows": rows}
    if include_breakdown:
        result["breakdown"] = breakdown(rows)
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("current", type=Path)
    parser.add_argument("--prior", type=Path)
    parser.add_argument("--breakdown", action="store_true",
                        help="keep client stages separate and bound slow saves by write path")
    args = parser.parse_args()
    print(json.dumps(summarize(json.loads(args.current.read_text(encoding="utf-8-sig")),
                               json.loads(args.prior.read_text(encoding="utf-8-sig")) if args.prior else None,
                               include_breakdown=args.breakdown),
                     indent=2))
