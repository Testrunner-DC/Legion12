"""Compare consecutive, isolated test-login receipts. No network or database access.

Input is a JSON list of samples in acquisition order. Each sample contains
at, since, version, active, loginRoundTripMs and Login. Login contains
attempts, failures, bins (11 counts, failures, timeouts) and peak.totalMs.
Use only for an otherwise idle test server with one known successful login
per sample. Counts do not identify users or prove a particular request ID.
"""
import json
import math
import sys
from datetime import datetime


# Keep aligned with L12ExperienceMetrics.Bounds (checked by the companion test).
BOUNDS = (16, 50, 100, 250, 350, 500, 1000, 1500, 3000, 5000)


def require(ok):
    if not ok:
        raise ValueError("Inconsistent or non-isolated samples")


def timestamp(iso):
    value = datetime.fromisoformat(iso.replace("Z", "+00:00"))
    require(value.tzinfo is not None)
    return value


def milliseconds(value):
    require(type(value) in (int, float) and math.isfinite(value) and value >= 0)
    return value


def compare(samples):
    require(isinstance(samples, list) and samples)
    first = samples[0]
    require(isinstance(first["version"], str) and first["version"].strip())
    previous_at = timestamp(first["since"])
    previous_bins = [0] * (len(BOUNDS) + 3)
    previous_peak = None
    result = []
    for index, sample in enumerate(samples, 1):
        at = timestamp(sample["at"])
        require(sample["since"] == first["since"] and sample["version"] == first["version"])
        require(at > previous_at and type(sample["active"]) is int and sample["active"] == 0)
        login = sample["Login"]
        bins = login["bins"]
        require(isinstance(bins, list) and len(bins) == len(previous_bins))
        require(all(type(n) is int and n >= 0 for n in bins))
        require(type(login["attempts"]) is int and login["attempts"] == index)
        require(type(login["failures"]) is int and login["failures"] == 0 and bins[-2:] == [0, 0])
        delta = [new - old for new, old in zip(bins, previous_bins)]
        require(min(delta) >= 0 and sum(delta) == 1)
        bucket = delta.index(1)
        floor = BOUNDS[bucket - 1] if bucket else 0
        ceiling = BOUNDS[bucket] if bucket < len(BOUNDS) else math.inf
        peak = milliseconds(login["peak"]["totalMs"])
        require(previous_peak is None or peak >= previous_peak)
        # A cumulative maximum only identifies this observation when it rose.
        exact = previous_peak is None or peak > previous_peak
        upper = min(ceiling, peak)
        require((not bucket or upper > floor) and (not exact or peak <= ceiling))
        elapsed = milliseconds(sample["loginRoundTripMs"])
        # The client receipt rounds its stopwatch to the nearest tenth of a millisecond.
        require(elapsed + 0.05 >= (peak if exact else floor))
        result.append(dict(login=index, roundTripMs=elapsed, exact=exact,
                           saveLowerMs=peak if exact else floor, saveUpperMs=upper,
                           outsideSaveAtLeastMs=round(max(0, elapsed - upper), 3)))
        previous_at, previous_peak, previous_bins = at, peak, bins
    return result


if __name__ == "__main__":
    try:
        summary = compare(json.load(sys.stdin))
    except (ValueError, TypeError, AttributeError, KeyError, OverflowError):
        sys.exit("Expected consecutive isolated successful login receipts from one service run.")
    print(json.dumps(summary, allow_nan=False))
