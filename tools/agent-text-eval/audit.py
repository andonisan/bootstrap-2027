import json, re, sys, os
DOC = re.compile(r'(?:[\w.\-/<>*]+/)?[\w.\-*]+\.md\b|\.agents/[\w/.\-]*|docs/(?:decisions|practices)[\w/.\-]*|check-decisions\.mjs|check-practices\.mjs|ask\.mjs')
def audit(path):
    opened, skills, bash_docs, init, result = [], [], [], {}, {}
    turns = 0
    for line in open(path, errors='replace'):
        try: e = json.loads(line)
        except Exception: continue
        if e.get('type') == 'system' and e.get('subtype') == 'init':
            init = {'slash_commands': e.get('slash_commands'), 'skills': e.get('skills'), 'model': e.get('model'), 'tools': e.get('tools')}
        if e.get('type') == 'result':
            result = {k: e.get(k) for k in ('num_turns', 'total_cost_usd', 'duration_ms', 'is_error', 'subtype')}
            result['denials'] = len(e.get('permission_denials') or [])
        if e.get('type') != 'assistant': continue
        message = e.get('message') or {}
        for c in message.get('content', []):
            if c.get('type') != 'tool_use': continue
            turns += 1
            name, inp = c.get('name'), c.get('input', {})
            if name == 'Read': opened.append(inp.get('file_path', ''))
            elif name == 'Skill': skills.append(inp.get('skill'))
            elif name in ('Bash', 'Grep', 'Glob'):
                text = ' '.join(str(v) for v in inp.values())
                bash_docs += DOC.findall(text)
    root = None
    for p in opened:
        m = re.search(r'/runs/[^/]+/', p)
        if m: root = m.group(0); break
    rel = lambda p: re.sub(r'^.*/runs/[^/]+/', '', p)
    docs_read = sorted({rel(p) for p in opened if p.endswith('.md')})
    return {'init': init, 'result': result, 'tool_calls': turns, 'md_read': docs_read, 'skills_invoked': skills, 'doc_mentions_in_shell': sorted(set(rel(d) for d in bash_docs)), 'files_read': len(set(opened))}
if __name__ == '__main__':
    for p in sys.argv[1:]:
        a = audit(p)
        out = os.path.join(os.path.dirname(p), 'audit.json')
        json.dump(a, open(out, 'w'), indent=1)
        print(os.path.basename(os.path.dirname(p)), a['result'], 'md_read=', a['md_read'], 'skills=', a['skills_invoked'], 'shell_docs=', a['doc_mentions_in_shell'][:12])
