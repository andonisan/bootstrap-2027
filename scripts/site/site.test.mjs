import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { join } from 'node:path';
import { test } from 'node:test';
import { catalogConfig, rewriteDecisionLinks } from './catalog.mjs';
import { dashboardPage, groupSteps } from './dashboard.mjs';
import { casesOf, parseFeature } from './gherkin.mjs';
import { supplyChain } from './supply.mjs';

const ROOT = join(import.meta.dirname, '../..');
const steps = JSON.parse(spawnSync('node', ['scripts/verify.mjs', '--list'], { cwd: ROOT, encoding: 'utf8' }).stdout);
const VIEWS = ['overview', 'pipeline', 'signals', 'delivery', 'architecture', 'events', 'contracts', 'flags', 'decisions', 'practices', 'specs', 'supply-chain'];
const page = (data = {}) => dashboardPage({ steps, health: { failures: [], signals: [] }, baseline: { floors: {} }, tokens: '', commit: 'abc', ...data });
const count = (html, text) => html.split(text).length - 1;

test('every step of verify.mjs has a group on the dashboard', () => {
  const groups = groupSteps(steps);
  assert.equal(groups.reduce((sum, group) => sum + group.steps.length, 0), steps.length);
});

test('a step without a group, or a group entry without a step, fails', () => {
  assert.throws(() => groupSteps([...steps, { id: 'new-step' }]), /no group for new-step/);
  assert.throws(() => groupSteps(steps.filter((step) => step.id !== 'trivy')), /no such step trivy/);
});

test('decision links point at GitHub; other links stay', () => {
  const text = '- [Mail](../../../decisions/2026-12-05-mail-through-mailpit.md) and [the event](../events/Assignment)';
  assert.equal(rewriteDecisionLinks(text),
    '- [Mail](https://github.com/andonisan/bootstrap-2027/blob/main/docs/decisions/2026-12-05-mail-through-mailpit.md) and [the event](../events/Assignment)');
});

test('the catalog fails its build on a broken link or anchor, without telemetry', () => {
  const config = catalogConfig('/x/catalog/');
  assert.match(config, /"onBrokenLinks": "error"/);
  assert.match(config, /"onBrokenAnchors": "error"/);
  assert.match(config, /"telemetry": false/);
  assert.match(config, /"base": "\/x\/catalog\/"/);
});

test('the dashboard has one view per sidebar link, and the two embeds load only when their view opens', () => {
  const html = page();
  for (const id of VIEWS) {
    assert.equal(count(html, `<section class="view" id="${id}" data-view`), 1, id);
    assert.ok(html.includes(`<li><a href="#${id}"`), id);
  }
  assert.equal(count(html, 'data-view '), VIEWS.length);
  assert.ok(html.includes('<iframe data-src="architecture/"'));
  assert.ok(html.includes('<iframe data-src="catalog/"'));
  assert.doesNotMatch(html, /<iframe[^>]* src=/);
  assert.ok(html.includes('<a class="btn" href="architecture/">Open full view</a>'));
  assert.ok(html.includes('<a class="btn" href="catalog/">Open the catalog</a>'));
});

test('the dashboard loads nothing from another host and its script writes no markup', () => {
  const html = page();
  assert.doesNotMatch(html, /(src|href)="(https?:)?\/\/(?!github\.com\/andonisan\/bootstrap-2027)/);
  assert.doesNotMatch(html, /@import|url\(/);
  assert.doesNotMatch(html, /innerHTML|insertAdjacentHTML|document\.write|eval\(|new RegExp|new Function/);
});

test('the dashboard reads its numbers from the build and escapes them', () => {
  const html = page({
    health: { failures: [], signals: [{ id: 'a', name: 'A <b>', group: 'code', value: 1, floor: { min: 1, noise: 2 }, mode: 'threshold', source: 'x & y' }, { id: 'b', group: 'code' }, { id: 'c', group: 'new' }] },
    baseline: { floors: { a: {}, b: {} } },
    commit: '<abcdef0123>',
  });
  assert.ok(html.includes(`runs ${steps.length} steps`));
  assert.ok(html.includes('holds 2 floors'));
  assert.ok(html.includes('nothing got worse, and 2 more signals were reported'));
  assert.ok(html.includes('3 signals, 1 with a floor'));
  assert.ok(html.includes('Every signal at or above its floor'));
  assert.ok(html.includes('A &lt;b&gt;'));
  assert.ok(html.includes('x &amp; y'));
  assert.ok(html.includes('<small>noise 2</small>'));
  assert.ok(html.includes('&lt;abcdef'));
  assert.ok(!html.includes('<abcdef'));
  assert.ok(html.includes('data-tags="floor"'));
  assert.ok(html.includes('data-tags="report"'));
});

test('the dashboard shows the mode of each step, the gaps, the AI share, a failed step and the trend of a floor', () => {
  const reporting = steps.map((step) => ({ ...step, mode: step.id === 'module-coupling' ? 'report' : 'blocking' }));
  const signals = [
    { id: 'tests.count', group: 'tests', name: 'Tests', value: 300, floor: { min: 278 }, status: 'worse' },
    { id: 'ai.assisted-commits', group: 'ai', name: 'AI', unit: '%', value: 97.5, count: 78, total: 80 },
    { id: 'ci.step.trivy', group: 'ci', name: 'Step trivy', unit: 's', value: 12.3, detail: 'FAIL' },
    { id: 'dora.lead-time', group: 'dora', name: 'Lead time', unit: 'h', value: 0.5, detail: 'median of 3' },
  ];
  const health = {
    failures: ['tests.count fell'], signals,
    steps: [{ id: 'module-coupling', mode: 'report', expected: 'threshold', why: 'later', gap: true }],
    modes: { gaps: [{ key: 'step:module-coupling', mode: 'report', expected: 'threshold', why: 'later <soon>' }] },
  };
  const run = (commit, value) => ({ commit, date: '2026-12-05', values: { 'tests.count': value }, floors: { 'tests.count': 278 } });
  const html = page({ steps: reporting, health, baseline: { floors: { 'tests.count': {} } }, history: { version: 1, runs: [run('a', 280), run('b', 300)] } });
  assert.equal(count(html, '<li><a class="sq '), steps.length);
  assert.ok(html.includes('class="sq mode-report gap" href="#pipeline" title="module-coupling:'));
  assert.ok(html.includes('class="sq mode-blocking failed" href="#pipeline" title="trivy:'));
  assert.ok(html.includes(`${steps.length - 1} of ${steps.length} block`));
  assert.ok(html.includes('<tr data-row data-tags="report gap"><td><code>module-coupling</code>'));
  assert.ok(html.includes('12.3 s <small class="danger">FAIL</small>'));
  assert.ok(html.includes('Not yet in their mode'));
  assert.ok(html.includes('later &lt;soon&gt;'));
  assert.ok(html.includes('1 signal worse than its floor'));
  assert.ok(html.includes('<a class="pill worse" href="#signals">'));
  assert.ok(html.includes('<tr data-row data-tags="floor worse" class="worse">'));
  assert.ok(html.includes('co-wrote 97.5% of the commits on main (78 of 80)'));
  assert.ok(html.includes(`same ${steps.length - 1} blocking steps and 1 floors`));
  assert.ok(html.includes('<td><svg class="spark"'));
  assert.ok(html.includes('median of 3'));
});

test('without history, gaps, the AI share or the DORA signals, the dashboard leaves them out and says so', () => {
  const html = page({ health: { failures: [], signals: [{ id: 'a', group: 'code', floor: { min: 1 } }] }, baseline: { floors: { a: {} } } });
  assert.ok(!html.includes('<svg'));
  assert.ok(!html.includes('Not yet in their mode'));
  assert.ok(!html.includes('co-wrote'));
  assert.ok(html.includes('This build did not measure the DORA signals.'));
  assert.ok(html.includes('This build has no model.'));
  assert.ok(html.includes('This build read no decision.'));
});

test('a build without reports says how to produce them, and one with them links them', () => {
  const without = page();
  assert.ok(without.includes('This build has no SBOM'));
  assert.ok(without.includes('This build has no run report.'));
  assert.ok(without.includes('<code>aspire do ci</code>'));
  assert.ok(without.includes('<p>Not in this build</p>'));
  assert.doesNotMatch(without, /href="specs\/"|sbom\.cdx\.json/);
  const supply = supplyChain({
    sbom: { components: [
      { name: 'left<pad', version: '1.0.0', purl: 'pkg:npm/left-pad@1.0.0', licenses: [{ license: { id: 'WTFPL' } }] },
      { name: 'left<pad', version: '1.0.0', purl: 'pkg:npm/left-pad@1.0.0' },
      { name: 'Quiet', version: '2.0.0', purl: 'pkg:nuget/Quiet@2.0.0' },
      { name: 'the app itself', type: 'application' },
    ] },
    summary: { components: 2, licenses: { WTFPL: 1, MIT: 1 }, accepted: [], findings: [] },
    policy: { exceptions: [
      { packages: 'pkg:npm/left-pad@*', license: 'WTFPL', accept: true, reason: 'No condition on use' },
      { packages: 'pkg:nuget/Quiet@*', license: 'MIT', reason: 'Trivy reads no licence' },
    ] },
  });
  assert.deepEqual(supply.packages.map((p) => [p.name, p.ecosystem, p.license, p.fromPolicy]), [['left<pad', 'npm', 'WTFPL', false], ['Quiet', 'nuget', 'MIT', true]]);
  const html = page({ published: { specs: true, sbom: true }, supply });
  assert.ok(html.includes('<p>2 packages, 1 accepted exception</p>'));
  assert.ok(html.includes('<td>left&lt;pad</td><td>1.0.0</td><td>npm</td><td><code>WTFPL</code></td>'));
  assert.ok(html.includes('<code>MIT</code><small>from the policy</small>'));
  assert.ok(html.includes('No condition on use'));
  assert.ok(html.includes('<span style="width:100.0%"></span>'));
  assert.ok(html.includes('href="sbom/sbom.cdx.json" download'));
  assert.ok(html.includes('href="specs/"'));
});

test('the architecture, events and decisions views list what the model and the frontmatter hold', () => {
  const html = page({
    commit: 'abc1234',
    model: {
      resources: [{ name: 'api', type: 'ProjectResource', at: 'src/AppHost.cs:22' }, { name: 'postgres', type: 'PostgresServerResource' }],
      resourceReferences: [{ from: 'api', to: 'postgres', kind: 'WaitFor' }, { from: 'api', to: 'postgres', kind: 'WithReference' }],
      modules: [{ name: 'Todos', project: 'src/Modules/Todos/Bootstrap.Modules.Todos', schema: 'todos', tables: ['todos.Items'], outbox: 'todos.OutboxMessages' }],
      relationships: [{ upstream: 'Todos', downstream: 'Notifications', pattern: 'AntiCorruptionLayer', events: ['Assignment'] }],
      endpoints: [{ module: 'Todos', method: 'GET', route: '/api/lists', writes: [] }],
      domainEvents: [{ name: 'ItemAssigned', module: 'Todos', raisedBy: [{ name: 'Item.AssignTo' }], mapsTo: { name: 'Assignment' } }],
      integrationEvents: [{ name: 'Assignment', owner: 'Todos', mappedFrom: ['ItemAssigned'], at: 'src/Contracts/Assignment.cs:6' }],
      handlers: [{ name: 'NotifyAssignee', module: 'Notifications', event: 'Assignment', effects: [{ kind: 'mail', target: 'SMTP' }] }],
    },
    decisions: [{ id: 'one', title: 'One "model"', status: 'accepted', date: '2026-12-05', enforcedBy: ['model'], tags: ['docs', 'ci'], modules: ['Todos'], file: 'docs/decisions/one.md' }],
    glossaries: { Todos: 9 },
  });
  assert.ok(html.includes('<p>1 module, 2 resources</p>'));
  assert.match(html, /<a href="[^"]+\/blob\/main\/src\/Modules\/Todos\/GLOSSARY\.md" title="The module's GLOSSARY\.md">Todos<\/a><small>schema todos<\/small><small>9 terms<\/small>/);
  assert.ok(html.includes('<p>2 events, 1 handler</p>'));
  assert.ok(html.includes('<p>1 decision</p>'));
  assert.ok(html.includes('<code>postgres</code> <span class="muted">WaitFor, WithReference</span>'));
  assert.ok(html.includes('href="https://github.com/andonisan/bootstrap-2027/blob/abc1234/src/AppHost.cs#L22"'));
  assert.ok(html.includes('<code>NotifyAssignee</code> <span class="muted">Notifications</span>'));
  assert.ok(html.includes('mail <code>SMTP</code>'));
  assert.ok(html.includes('<tr data-row data-tags="docs ci">'));
  assert.ok(html.includes('href="https://github.com/andonisan/bootstrap-2027/blob/main/docs/decisions/one.md">One &quot;model&quot;</a>'));
  assert.ok(html.includes('<a class="tag" href="#pipeline"><code>model</code></a>'));
  assert.ok(html.includes('data-chip="ci" aria-pressed="false">ci 1</button>'));
});

test('the practices view lists each sheet with its decisions, rules and steps, or why nothing enforces it', () => {
  const html = page({
    decisions: [{ id: 'one', title: 'One <decision>', status: 'accepted', file: 'docs/decisions/one.md' }],
    practices: [
      { id: 'enforced', title: 'Errors as values', file: 'docs/practices/enforced.md', decisions: ['one'], rules: ['CQS008'], steps: ['api-build'] },
      { id: 'written', title: 'Only written', file: 'docs/practices/written.md', decisions: ['gone'], rules: [], steps: [], unenforcedReason: 'A choice of <framework>.' },
    ],
  });
  assert.ok(html.includes('<p>2 practices, each with the reason behind it</p>'));
  assert.ok(html.includes('href="https://github.com/andonisan/bootstrap-2027/blob/main/docs/practices/enforced.md">Errors as values</a>'));
  assert.ok(html.includes('href="https://github.com/andonisan/bootstrap-2027/blob/main/docs/decisions/one.md">One &lt;decision&gt;</a>'));
  assert.ok(html.includes('<span class="tag"><code>CQS008</code></span>'));
  assert.ok(html.includes('<a class="tag" href="#pipeline"><code>api-build</code></a>'));
  assert.ok(html.includes('<td class="wrap">gone</td>'));
  assert.ok(html.includes('<span class="muted">A choice of &lt;framework&gt;.</span>'));
});

test('the contracts view groups the endpoints by tag and lists each event with who sends and receives it', () => {
  const contracts = {
    openApi: { paths: {
      '/api/lists': { get: { tags: ['Todos'], operationId: 'GetLists', summary: 'Every <list>', responses: { 200: {} } }, post: { tags: ['Todos'], responses: { 201: {}, 400: {} } } },
      '/api/other': { delete: { responses: { 204: {} } }, parameters: [] },
    } },
    asyncApi: {
      channels: { Assignment: { address: 'Bootstrap.Modules.Todos.Contracts.Assignment' } },
      operations: {
        'Todos.send.Assignment': { action: 'send', channel: { $ref: '#/channels/Assignment' }, tags: [{ name: 'Todos' }] },
        'Notifications.receive.Assignment': { action: 'receive', channel: { $ref: '#/channels/Assignment' }, tags: [{ name: 'Notifications' }] },
      },
      components: { messages: { Assignment: { summary: 'An item got an assignee' } }, schemas: { Assignment: { properties: { itemId: {}, assignee: {} } } } },
    },
  };
  const html = page({ contracts });
  assert.ok(html.includes('<p>3 HTTP endpoints, 1 integration event</p>'));
  assert.ok(html.includes('<code>GET /api/lists</code><small>GetLists</small>'));
  assert.ok(html.includes('Every &lt;list&gt;'));
  assert.ok(html.includes('<span class="tag"><code>201</code></span><span class="tag"><code>400</code></span>'));
  assert.ok(html.includes('Todos <span class="muted small">2</span>'));
  assert.ok(html.includes('Untagged <span class="muted small">1</span>'));
  assert.ok(html.includes('<td><span class="tag">Todos</span></td><td><span class="tag">Notifications</span></td>'));
  assert.ok(html.includes('<span class="tag"><code>itemId</code></span><span class="tag"><code>assignee</code></span>'));
  assert.ok(html.includes('href="contracts/openapi.json" download'));
  assert.ok(html.includes('href="contracts/asyncapi.json" download'));
  const without = page();
  assert.ok(without.includes('This build has no OpenAPI document.'));
  assert.ok(without.includes('This build has no AsyncAPI document.'));
  assert.ok(without.includes('<p>0 HTTP endpoints, 0 integration events</p>'));
});

const FEATURE = `# a comment
@lists
Feature: Lists and their items
  A list holds the items of one piece of work.
  It stays open until someone completes it.

  Background:
    Given a list called "Moving house"

  @smoke @fast
  Scenario: An item is added open
    When I add "Book the van" for Ana
    Then the mails to Ana are exactly:
      | subject      |
      | Book the van |
    But nothing else happens

  Scenario Outline: The title is at most 200 characters long
    When I add an item with a title of <length> characters
    Then the request is <outcome>

    Examples:
      | length | outcome  |
      | 200    | accepted |
      | 201    | refused  |
`;

test('a feature file is read into its description, background, scenarios, steps, tables and examples', () => {
  const feature = parseFeature(FEATURE);
  assert.equal(feature.name, 'Lists and their items');
  assert.deepEqual(feature.tags, ['lists']);
  assert.equal(feature.description, 'A list holds the items of one piece of work. It stays open until someone completes it.');
  assert.deepEqual(feature.background.steps, [{ keyword: 'Given', text: 'a list called "Moving house"' }]);
  const [plain, outline] = feature.scenarios;
  assert.equal(feature.scenarios.length, 2);
  assert.deepEqual([plain.name, plain.outline, plain.tags], ['An item is added open', false, ['smoke', 'fast']]);
  assert.deepEqual(plain.steps.map((step) => step.keyword), ['When', 'Then', 'But']);
  assert.deepEqual(plain.steps[1].table, [['subject'], ['Book the van']]);
  assert.equal(outline.outline, true);
  assert.deepEqual(outline.examples, [[['length', 'outcome'], ['200', 'accepted'], ['201', 'refused']]]);
  assert.deepEqual([casesOf(plain), casesOf(outline)], [1, 2]);
});

test('the specifications view shows each scenario with its steps and counts an outline once per example row', () => {
  const html = page({ features: [{ ...parseFeature(FEATURE), file: 'tests/Lists.feature' }] });
  assert.ok(html.includes('1 feature, 2 scenarios, 3 cases'));
  assert.ok(html.includes('<p>2 scenarios, 3 cases with their examples</p>'));
  assert.ok(html.includes('<summary>An item is added open<small>@smoke @fast</small></summary>'));
  assert.ok(html.includes('<li><span class="kw">Given</span> a list called &quot;Moving house&quot;</li>'));
  assert.ok(html.includes('title of &lt;length&gt; characters'));
  assert.ok(html.includes('<small>2 examples</small>'));
  assert.ok(html.includes('<td>201</td><td>refused</td>'));
});

test('the specifications of the repository parse, each scenario with a name and a step', () => {
  const dir = join(ROOT, 'tests/Bootstrap.Specs/Features');
  const list = spawnSync('git', ['ls-files', '*.feature'], { cwd: dir, encoding: 'utf8' }).stdout.split('\n').filter(Boolean);
  assert.ok(list.length > 0);
  for (const name of list) {
    const feature = parseFeature(spawnSync('git', ['show', `HEAD:./${name}`], { cwd: dir, encoding: 'utf8' }).stdout);
    assert.ok(feature.name && feature.scenarios.length > 0, name);
    for (const scenario of feature.scenarios) assert.ok(scenario.name && scenario.steps.length > 0, `${name}: ${scenario.name}`);
  }
});

test('the flags view lists each flag with its owner, its endpoints and the days it has left', () => {
  const featureFlags = [{ key: 'due-dates', description: 'Changing a due date.', owner: 'Todos', removeBy: '2027-03-31', at: 'src/Flags.cs:9', endpoints: ['PUT /due-date'] }];
  const html = page({ model: { featureFlags }, builtOn: '2027-03-01T10:00:00Z' });
  assert.ok(html.includes('<code>due-dates</code><small>Changing a due date.</small>'));
  assert.ok(html.includes('30 days left'));
  assert.ok(html.includes('<code>PUT /due-date</code>'));
  assert.ok(page({ model: { featureFlags }, builtOn: '2027-04-02T00:00:00Z' }).includes('<small class="danger">2 days past</small>'));
  assert.ok(page().includes('This build has no feature flag.'));
});

test('the flags view says the kind of each flag and where its state is, and that an ops flag has no day to be removed by', () => {
  const featureFlags = [
    { key: 'due-dates', kind: 'Release', description: 'Changing a due date.', owner: 'Todos', removeBy: '2027-03-31', at: 'src/Flags.cs:9', endpoints: [] },
    { key: 'live-refresh', kind: 'Ops', description: 'Reads again.', owner: 'Todos', at: 'src/Flags.cs:17', endpoints: [] },
  ];
  const html = page({ model: { featureFlags }, builtOn: '2027-03-01T10:00:00Z' });
  assert.ok(html.includes('Release<small>configuration of each deploy</small>'));
  assert.ok(html.includes('Ops<small>PostgreSQL, set on the admin screen: off or on</small>'));
  assert.ok(html.includes('<span class="muted">none</span><small>kept while its feature is</small>'));
});
