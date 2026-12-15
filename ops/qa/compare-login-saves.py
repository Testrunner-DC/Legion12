"""Compare consecutive, isolated test-login receipts. No network or database access.

Input is a JSON list of samples in acquisition order. Each sample contains
at, since, version, active, loginRoundTripMs and Login. Login contains
attempts, failures, bins (11 counts, failures, timeouts) and peak.totalMs.
Optional loginAppMs is the login response's Server-Timing app duration
through header start. Optional connectMs is separately measured connection
setup. Do not infer where the unmeasured remainder was spent.
Use only for a controlled test with one known successful login per sample. Counts do not identify users or prove a particular request ID.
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
    since = previous_at = timestamp(first["since"])
    previous_bins = [0] * (len(BOUNDS) + 3)
    previous_peak = None
    result = []
    for index, sample in enumerate(samples, 1):
        at = timestamp(sample["at"])
        require(timestamp(sample["since"]) == since and sample["version"] == first["version"])
        if "upperBoundsMs" in sample:
            require(sample["upperBoundsMs"] == list(BOUNDS))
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
        if "loginAppMs" in sample:
            app = milliseconds(sample["loginAppMs"])
            # Client and server each round to 0.1 ms. A changed peak is exact,
            # while an unchanged peak is only an upper bound on this save.
            require(app <= elapsed + 0.1 and app + 0.05 >= (peak if exact else floor))
            result[-1].update(appMs=app, outsideAppMs=round(max(0, elapsed - app), 3),
                              appOutsideSaveAtLeastMs=round(max(0, app - upper), 3))
            if "connectMs" in sample:
                setup = milliseconds(sample["connectMs"])
                require(setup + app <= elapsed + 0.15)
                result[-1].update(connectMs=setup, remainingMs=round(max(0, elapsed - setup - app), 3))
        else:
            require("connectMs" not in sample)
        previous_at, previous_peak, previous_bins = at, peak, bins
    return result


if __name__ == "__main__":
    try:
        summary = compare(json.load(sys.stdin))
    except (ValueError, TypeError, AttributeError, KeyError, OverflowError):
        sys.exit("Expected consecutive isolated successful login receipts from one service run.")
    print(json.dumps(summary, allow_nan=False))
