#!/usr/bin/env bash
# usage: run.sh <task t1|t2> <cond A|B|C> <rep>
set -u
task=$1; cond=$2; rep=$3
E=/tmp/claude-0/s/010579224405/scratchpad/eval
export PATH=/opt/node24/bin:/opt/dotnet:/root/.local/bin:/root/.dotnet/tools:$PATH DOTNET_ROOT=/opt/dotnet DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 IS_SANDBOX=1
id=$task-$cond-$rep
dir=$E/runs/$id
rm -rf $dir; mkdir -p $E/runs $E/out/$id
branch=cond$cond; [ $task = t2 ] && branch=cond$cond-review
git clone -q --branch $branch $E/origin $dir
cd $dir
git branch -q base origin/cond$cond
git checkout -q -b work
git branch -q -D $branch
git remote remove origin
git config user.name "dev"; git config user.email "dev@example.com"
pnpm install --frozen-lockfile >/dev/null 2>&1
node scripts/verify.mjs --step api-restore >/dev/null 2>&1
if [ $task = t2 ]; then mkdir -p .loop/7 && cp $E/harness/t2/loop/* .loop/7/ && mv .loop/7/plan.md.txt .loop/7/plan.md; fi
start=$(date +%s)
timeout 3000 claude -p "$(cat $E/harness/$task/prompt.txt)" --model sonnet --setting-sources project --strict-mcp-config --dangerously-skip-permissions --output-format stream-json --verbose > $E/out/$id/transcript.jsonl 2> $E/out/$id/stderr.log
echo "exit=$? seconds=$(( $(date +%s) - start ))" > $E/out/$id/run.txt
