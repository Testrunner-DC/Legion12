#!/usr/bin/env bash
# 正式服 deploy-l12-release.sh 快照退役规则的行为回归（只读源代码抽取函数，在临时目录运行）。
set -Eeuo pipefail
umask 077

source_file="${1:?actual production deployment source required}"
fixture_base="${2:?explicit synthetic output root required}"
[[ "$fixture_base" == /* && "$fixture_base" != / && -d "$fixture_base" && ! -L "$fixture_base" ]] || exit 2
fixture_base="$(readlink -f "$fixture_base")"
owner_root="$(mktemp -d "${fixture_base}/l12-prod-retention-XXXXXX")"
printf 'l12-prod-retention-owned-v1\n' > "$owner_root/OWNED"
passed=0
suite_done=0
cleanup() {
  if (( suite_done == 0 )); then printf 'FAILED synthetic root retained: %s\n' "$owner_root" >&2; return; fi
  [[ "$owner_root" == "$fixture_base/"l12-prod-retention-* && "$(readlink -f "$owner_root")" == "$owner_root" \
    && "$(cat "$owner_root/OWNED")" == l12-prod-retention-owned-v1 ]] || return 1
  rm -rf -- "$owner_root"
}
trap cleanup EXIT

helpers="$owner_root/actual-functions.sh"
for name in assert_cleanup_root prune_runtime_backups; do
  awk -v start="$name() {" '
    { sub(/\r$/, "") }
    $0 == start { copying=1; found=1 }
    copying { print }
    copying && $0 == "}" { done=1; exit }
    END { if (!found || !done) exit 42 }
  ' "$source_file" >> "$helpers"
done
source "$helpers"
log() { printf '%s\n' "$*" >> "$owner_root/operations.log"; }
fail() { printf 'FAIL: %s\n' "$*" >&2; exit 1; }

seed_case() {
  local name="$1" index commit stamp archive payload
  case_root="$owner_root/$name"
  mkdir -p "$case_root/backups" "$case_root/failures" "$case_root/reconciled-failures" "$case_root/payload"
  runtime_backup_dir="$case_root/backups"; failure_dir="$case_root/failures"; reconciled_failure_dir="$case_root/reconciled-failures"
  prune_runtime_backups_enabled=1; runtime_backup_keep_groups=2; runtime_backup=""
  printf 'synthetic runtime payload, no player data\n' > "$case_root/payload/synthetic.txt"
  snapshots=()
  # 提交号与时间戳反向：只有按时间戳排序才能得到正确的最近两组与最旧候选。
  for index in 1 2 3 4 5; do
    printf -v commit '%012x' "$((6 - index))"
    printf -v stamp '20261201T00000%sZ' "$index"
    archive="$runtime_backup_dir/runtime-before-$commit-$stamp.tar.gz"
    tar -czf "$archive" -C "$case_root/payload" .
    # 生产（Linux GNU coreutils）在重定向时写入「<hash>  <name>」；Git Bash 的 sha256sum 会写成「<hash> *<name>」，此处固定为生产格式。
    hash="$(sha256sum "$archive" | awk '{ print $1 }')"
    printf '%s  %s\n' "$hash" "$(basename "$archive")" > "$archive.sha256"
    printf '{"schema":1,"verified":true,"backupSha256":"%s","sqliteQuickCheck":"ok","schemaAnchorsVerified":true,"latestDatabaseAndWalEqualBackup":true}\n' "$hash" > "$archive.proof.json"
    snapshots+=("$archive")
  done
}
count_archives() { find "$runtime_backup_dir" -maxdepth 1 -type f -name 'runtime-before-*.tar.gz' | wc -l; }
cold_marker() {
  local archive="$1" name expected
  name="$(basename "$archive")"
  expected="$(awk 'NR==1 { print $1 }' "$archive.sha256")"
  printf '{"schema":1,"verified":true,"archive":"%s","sha256":"%s","bytes":%s}\n' "$name" "$expected" "${2:-$(wc -c < "$archive")}" > "$archive.cold-verified.json"
}
expect_rejection() {
  if prune_runtime_backups; then fail "accepted unsafe state in $case_root"; fi
  [[ "$(count_archives)" == 5 ]] || fail "removed file on rejection in $case_root"
}
case_passed() { passed=$((passed + 1)); printf 'ok %s\n' "$1"; }

# 1. 默认开关关闭时只统计，不删除。
seed_case default-off
prune_runtime_backups_enabled=0
cold_marker "${snapshots[0]}"
prune_runtime_backups
[[ "$(count_archives)" == 5 && -f "${snapshots[0]}" ]] || fail 'default-off deleted an archive'
case_passed default-off

# 2. 打开开关但没有任何冷存回执：一份都不删除。
seed_case no-cold-proof
prune_runtime_backups
[[ "$(count_archives)" == 5 && -f "${snapshots[0]}" ]] || fail 'missing cold proof still deleted'
case_passed no-cold-proof

# 3. 最旧一组有合法冷存回执：只退役最旧一份压缩包，校验文件与退役回执保留。
seed_case cold-verified
cold_marker "${snapshots[0]}"
cold_marker "${snapshots[1]}"
prune_runtime_backups
[[ "$(count_archives)" == 4 ]] || fail 'expected exactly one archive removed'
[[ ! -e "${snapshots[0]}" && -f "${snapshots[0]}.sha256" && -f "${snapshots[0]}.proof.json" ]] || fail 'sidecars must be kept'
[[ -f "${snapshots[0]}.retired.json" ]] || fail 'retirement receipt missing'
[[ -f "${snapshots[1]}" && -f "${snapshots[4]}" ]] || fail 'younger snapshots removed'
python3 -I -B - "${snapshots[0]}" <<'PY'
import json, pathlib, sys
path = pathlib.Path(sys.argv[1])
data = json.loads(pathlib.Path(str(path)+'.retired.json').read_text('utf8'))
assert data['status']=='removed' and data['removed']==path.name and data['keptSidecars'] is True
assert data['sha256']==pathlib.Path(str(path)+'.sha256').read_text().split()[0]
PY
case_passed cold-verified

# 4. 回执 SHA 不匹配：不删除。
seed_case bad-cold-proof
name="$(basename "${snapshots[0]}")"
printf '{"schema":1,"verified":true,"archive":"%s","sha256":"%064d","bytes":%s}\n' "$name" 0 "$(wc -c < "${snapshots[0]}")" > "${snapshots[0]}.cold-verified.json"
expect_rejection
case_passed bad-cold-proof

# 5. 逐份 PINNED：被钉住的旧快照保留，下一份有回执的可退役。
seed_case archive-pinned
: > "${snapshots[0]}.PINNED"
cold_marker "${snapshots[0]}"
cold_marker "${snapshots[1]}"
prune_runtime_backups
[[ -f "${snapshots[0]}" && ! -e "${snapshots[1]}" ]] || fail 'archive pin ignored'
case_passed archive-pinned

# 6. 全局 PINNED：全部保留。
seed_case global-pinned
: > "$runtime_backup_dir/PINNED"
cold_marker "${snapshots[0]}"
prune_runtime_backups
[[ "$(count_archives)" == 5 ]] || fail 'global PINNED ignored'
case_passed global-pinned

# 7. 被失败回执引用：保留；下一份有回执的可退役。
seed_case failure-referenced
printf 'runtimeBackup=%s\n' "${snapshots[0]}" > "$failure_dir/deploy-000000000001-20261201T000001Z.txt"
cold_marker "${snapshots[0]}"
cold_marker "${snapshots[1]}"
prune_runtime_backups
[[ -f "${snapshots[0]}" && ! -e "${snapshots[1]}" ]] || fail 'failure reference ignored'
case_passed failure-referenced

# 8. 最新两组即使带冷存回执也不退役。
seed_case keep-window
cold_marker "${snapshots[3]}"
cold_marker "${snapshots[4]}"
prune_runtime_backups
[[ "$(count_archives)" == 5 ]] || fail 'newest keep window removed'
case_passed keep-window


# 9. A reconciled receipt may be JSON, and the current snapshot is never eligible.
seed_case protected
runtime_backup="${snapshots[0]}"
printf '{"runtimeBackup":"%s"}\n' "${snapshots[1]}" > "$reconciled_failure_dir/recovery.json"
cold_marker "${snapshots[0]}"
cold_marker "${snapshots[1]}"
prune_runtime_backups
[[ "$(count_archives)" == 5 ]] || fail 'current/reconciled snapshot lost'
case_passed protected

# 10. A damaged recent proof cannot be counted in the keep window.
seed_case damaged-proof
cold_marker "${snapshots[0]}"
printf '{}\n' > "${snapshots[4]}.proof.json"
expect_rejection
case_passed damaged-proof

# 11. Missing evidence cannot be treated as an empty reference list.
seed_case missing-evidence
cold_marker "${snapshots[0]}"
rmdir "$failure_dir"
expect_rejection
case_passed missing-evidence

# 12. A pending receipt must never be overwritten or retried automatically.
seed_case interrupted-receipt
cold_marker "${snapshots[0]}"
printf 'pending\n' > "${snapshots[0]}.retired.json"
prune_runtime_backups
[[ "$(count_archives)" == 5 && "$(cat "${snapshots[0]}.retired.json")" == pending ]] || fail 'pending receipt bypassed'
case_passed interrupted-receipt

# 13. A read-only plan cannot cause a deletion.
seed_case plan
cold_marker "${snapshots[0]}"
prune_runtime_backups plan
[[ "$(count_archives)" == 5 && ! -e "${snapshots[0]}.retired.json" ]] || fail 'plan mutated snapshots'
case_passed plan

# 14. Equal UTC timestamps cannot be disambiguated with a commit hash.
seed_case ambiguous-clock
cold_marker "${snapshots[0]}"
mv "${snapshots[4]}" "${snapshots[4]/000005Z/000004Z}"
expect_rejection
case_passed ambiguous-clock

# 15. Failed/blocked releases or unreadable references must stop cleanup.
seed_case blocked
cold_marker "${snapshots[0]}"
: > "$case_root/deployment-blocked.txt"
expect_rejection
case_passed blocked

seed_case unreadable
cold_marker "${snapshots[0]}"
mkdir "$failure_dir/unreadable"
expect_rejection
case_passed unreadable

seed_case bad-checksum
cold_marker "${snapshots[0]}"
printf 'x' >> "${snapshots[4]}"
expect_rejection
case_passed bad-checksum

seed_case wrong-proof
cold_marker "${snapshots[0]}"
printf '{"schema":1,"verified":true,"backupSha256":"%064d","sqliteQuickCheck":"ok","schemaAnchorsVerified":true,"latestDatabaseAndWalEqualBackup":true}\n' 0 > "${snapshots[0]}.proof.json"
expect_rejection
case_passed wrong-proof

seed_case wrong-size
cold_marker "${snapshots[0]}" 999
expect_rejection
case_passed wrong-size

seed_case invalid-keep
cold_marker "${snapshots[0]}"
runtime_backup_keep_groups=1
expect_rejection
case_passed invalid-keep

suite_done=1
printf 'PASS %s production runtime backup retirement cases\n' "$((passed))"
