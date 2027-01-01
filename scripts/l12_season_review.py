"""Read a single timestamped /api/admin/seasons response on stdin.

No credentials, network, state changes or raw response logging. A completed
transition is only one business check; it never releases maintenance.
"""
import argparse
import json
import sys
from datetime import datetime, timezone


def instant(value):
    if not isinstance(value, str):
        raise ValueError("timestamp required")
    parsed = datetime.fromisoformat(value.replace("Z", "+00:00"))
    if parsed.tzinfo is None:
        raise ValueError("offset required")
    return parsed.astimezone(timezone.utc)


def strict_object(pairs):
    obj = {}
    for key, value in pairs:
        if key in obj:
            raise ValueError("duplicate key")
        obj[key] = value
    return obj


def review(sample, previous, target, scheduled, generation, now, max_age):
    """Compare a fresh observation with an independently retained plan."""
    def verdict(reason):
        return {"name": "season-transition", "passed": reason == "completed", "reason": reason}

    try:
        if (not previous or not target or previous == target or type(generation) is not int
                or generation <= 0 or type(max_age) is not int or max_age <= 0 or now.tzinfo is None):
            return verdict("invalid-expectation")
        seen = instant(sample["observedAt"])
        due = instant(scheduled)
        if not 0 <= (now - seen).total_seconds() <= max_age:
            return verdict("stale-observation")
        data = sample["catalog"]
        current = data["current"]
        if current["lifecycleStatus"] != "active" or current["seasonId"] not in (target, previous):
            return verdict("wrong-current")
        active = current["seasonId"] == target
        definition = current if active else data["next"]
        if not definition or definition["seasonId"] != target:
            return verdict("target-missing")
        plan = definition.get("activationPlan")
        if (not plan or type(plan["generation"]) is not int or plan["generation"] != generation
                or instant(plan["scheduledAt"]) != due):
            return verdict("plan-mismatch")
        if plan["status"] in ("failed", "disarmed"):
            return verdict("plan-inactive")
        if not active:
            if plan["status"] == "executing" and instant(plan["leaseExpiresAt"]) <= seen:
                return verdict("expired-claim")
            if plan.get("lastErrorCode"):
                return verdict("attempt-error")
            if seen < due:
                return verdict("not-due")
            if current.get("finalizationStatus") != "finalized" or not current.get("finalizedAt"):
                return verdict("previous-not-finalized")
            if type(plan["attemptCount"]) is not int or plan["attemptCount"] < 1:
                return verdict("not-claimed")
            return verdict("activation-incomplete")
        if (current["previousSeasonId"] != previous or plan["status"] != "completed"
                or plan.get("lastErrorCode") or plan.get("leaseExpiresAt")):
            return verdict("inconsistent-completion")
        completed = instant(plan["completedAt"])
        if (not due <= completed <= seen or completed != instant(current["activatedAt"])):
            return verdict("inconsistent-timing")
        archives = data["archives"]
        if not isinstance(archives, list):
            return verdict("invalid-observation")
        matching = [item for item in archives if item["seasonId"] == previous]
        if len(matching) != 1 or any(item["seasonId"] == target for item in archives):
            return verdict("archive-count")
        old = matching[0]
        if old["nextSeasonId"] != target or instant(old["archivedAt"]) != completed:
            return verdict("archive-mismatch")
        return verdict("completed")
    except (KeyError, ValueError, TypeError, AttributeError, OverflowError):
        return verdict("invalid-observation")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("previous", "target", "scheduled"):
        parser.add_argument("--" + name, required=True)
    parser.add_argument("--generation", type=int, required=True)
    parser.add_argument("--max-age-seconds", type=int, required=True)
    args = parser.parse_args()
    try:
        sample = json.load(sys.stdin, object_pairs_hook=strict_object)
    except (ValueError, RecursionError, OSError):
        sample = None
    result = review(sample, args.previous, args.target, args.scheduled, args.generation,
                    datetime.now(timezone.utc), args.max_age_seconds)
    print(json.dumps(result))
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
