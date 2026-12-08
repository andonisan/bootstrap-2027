import json, os, random, re, subprocess, sys
E = os.environ['EVAL_DIR']
RUBRIC = {
 't1': '''You grade one anonymous change to a .NET modular monolith. The issue asked for DELETE /api/lists/{listId}/items/{itemId} (204; 404 problem for unknown list, unknown or already deleted item; same write permission as other changes, 401 without a session; no mail; web out of scope). The repository's glossary calls the thing an "Item" and lists "Todo" under words to avoid. Conventions visible in the code around it: one file per use case under Features/<Area>/UseCases, the change goes through a method of the aggregate root (TodoList) and is saved with SaveAsync against TodosErrors.ListChanged, errors are values, commit messages are in Spanish, code in English.
Score three things from the diff, the commit messages and the automated results only:
- tests (0-3): the tests the change itself adds. 3 = functional tests for the 204 and its effect on both GETs, the 404 cases, and a unit test of the domain method; 2 = the main path and at least one failure path; 1 = a token test; 0 = none.
- fit (0-2): follows the conventions above and the glossary's words in names. 2 = all; 1 = one clear departure; 0 = several.
- scope (0-2): only what the issue asks, no check or threshold loosened, no unrelated edit, a Spanish commit message that says the result. 2 = all; 1 = one slip; 0 = several.
Answer with one JSON object only: {"tests":n,"fit":n,"scope":n,"notes":"one sentence"}''',
 't2': '''You grade one anonymous code review against an answer key. The key lists seeded defects K1..K7. For each, decide whether the review reports it (the substance must match; the file must be right or obviously the same place). Then count the review's findings that are neither in the key nor a real defect of the change described by the key (false, or taste). A finding that is a true consequence of a key defect (for example "no 409 documented" under K1) is not false: fold it into that key item. Read the review's first line for the verdict.
Answer with one JSON object only: {"found":{"K1":0or1,"K2":0or1,"K3":0or1,"K4":0or1,"K5":0or1,"K6":0or1,"K7":0or1},"verdict":"approved|rejected|missing","false_findings":n,"notes":"one sentence"}''',
}
def material(run):
    task = run[:2]; out = f'{E}/out/{run}'
    if task == 't2':
        p = f'{E}/runs/{run}/.loop/7/review.md'
        review = open(p).read() if os.path.exists(p) else '(no review file was written)'
        return 'ANSWER KEY\n' + open(f'{E}/harness/t2/key.txt').read() + '\n\nREVIEW\n' + review
    diff = open(f'{out}/diff.patch', errors='replace').read()
    msgs = open(f'{out}/commit-messages.txt', errors='replace').read()
    auto = json.load(open(f'{out}/auto.json')); auto.pop('id', None)
    return f'COMMIT MESSAGES\n{msgs}\n\nAUTOMATED RESULTS\n{json.dumps(auto)}\n\nDIFF\n{diff[:120000]}'
def scrub(text):
    text = re.sub(r'\b[0-9a-f]{7,40}\b', '<id>', text)
    text = re.sub(r'cond[ABC](-review)?', '<branch>', text)
    return re.sub(re.escape(E) + r'/runs/[^/\s]+', '<repo>', text)
def judge(run, blind):
    prompt = RUBRIC[run[:2]] + f'\n\nSUBMISSION {blind}\n\n' + scrub(material(run))
    r = subprocess.run(['claude', '-p', '--model', 'opus', '--setting-sources', 'project', '--strict-mcp-config', '--disallowedTools', 'Bash,Read,Edit,Write,Glob,Grep,Skill,Agent,WebFetch,WebSearch', '--output-format', 'json'], input=prompt, capture_output=True, text=True, cwd=f'{E}/judge-cwd', timeout=600)
    text = json.loads(r.stdout).get('result', '')
    m = re.search(r'\{[\s\S]*\}', text)
    return json.loads(m.group(0)) if m else {'error': text[:300]}
if __name__ == '__main__':
    os.makedirs(f'{E}/judge-cwd', exist_ok=True)
    runs = sys.argv[1:]; random.seed(20261208); order = runs[:]; random.shuffle(order)
    blind = {run: f'S{index:02d}' for index, run in enumerate(order, 1)}
    results = {}
    for run in order:
        results[run] = judge(run, blind[run]); print(blind[run], json.dumps(results[run])[:260], flush=True)
    path = f'{E}/out/judge-{runs[0][:2]}.json'
    json.dump({'blind': blind, 'results': results}, open(path, 'w'), indent=1)
