// The model's views and the questions agents ask of it, against a fixture model of two made-up modules.
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { events, flow, whoHandles } from '../ask.mjs';
import { writeCatalog } from './catalog.mjs';
import { parseFrontmatter } from '../check-decisions.mjs';
import { asyncApi, asyncApiProblems, openApiProblems } from './contracts.mjs';
import { contextMarkdown, contextPath, moduleContext } from './context.mjs';
import { contextMapMermaid, eventsMermaid, likeC4, withDecisions } from './views.mjs';

const FIXTURE = fileURLToPath(new URL('fixtures/model.json', import.meta.url));
const model = JSON.parse(readFileSync(FIXTURE, 'utf8'));
const ASK = fileURLToPath(new URL('../ask.mjs', import.meta.url));

test('flow by integration event: endpoint, domain method, domain event, mapping, outbox, handler and effects with file:line', () => {
  const answer = flow(model, 'OrderPlaced').join('\n');
  assert.match(answer, /^OrderPlaced: integration event of Orders {2}src\/Modules\/Orders\/Bootstrap\.Modules\.Orders\.Contracts\/OrderPlaced\.cs:6/);
  assert.match(answer, /POST \/api\/orders\/\{orderId:guid\}\/place {2}src\/.*OrderEndpoints\.cs:14/);
  assert.match(answer, /-> Order\.Place {2}src\/.*Order\.cs:30/);
  assert.match(answer, /-> domain event Placed {2}src\/.*OrderEvents\.cs:5/);
  assert.match(answer, /-> outbox orders\.OutboxMessages/);
  assert.match(answer, /InvoiceOrder \(Billing\) {2}src\/.*InvoiceOrder\.cs:14 {2}registered src\/.*BillingModule\.cs:20/);
  assert.match(answer, /mail SMTP {2}src\/.*SmtpSender\.cs:22 {2}via InvoiceOrder\.HandleAsync > ISender\.SendAsync > SmtpSender\.SendAsync/);
});

test('flow by domain event name finds the integration event it maps to', () => {
  assert.equal(flow(model, 'placed')[0], flow(model, 'OrderPlaced')[0]);
});

test('flow by route fragment lists the endpoint, what it calls and what handles what it sends', () => {
  const answer = flow(model, '/place').join('\n');
  assert.match(answer, /^POST \/api\/orders\/\{orderId:guid\}\/place/);
  assert.match(answer, /calls Order\.Place/);
  assert.match(answer, /sends OrderPlaced\n {4}InvoiceOrder \(Billing\)/);
  assert.match(flow(model, 'GET /api/orders').join('\n'), /sends no event/);
});

test('who-handles and events answer briefly, and nothing matching gives no lines', () => {
  assert.deepEqual(whoHandles(model, 'OrderPlaced').slice(0, 2), [
    'OrderPlaced  src/Modules/Orders/Bootstrap.Modules.Orders.Contracts/OrderPlaced.cs:6',
    '  InvoiceOrder (Billing)  src/Modules/Billing/Bootstrap.Modules.Billing/Handlers/InvoiceOrder.cs:14  registered src/Modules/Billing/Bootstrap.Modules.Billing/BillingModule.cs:20',
  ]);
  assert.deepEqual(events(model, 'orders'), [
    'Orders  src/Modules/Orders/Bootstrap.Modules.Orders/OrdersModule.cs:9',
    'publishes', '  OrderPlaced  src/Modules/Orders/Bootstrap.Modules.Orders.Contracts/OrderPlaced.cs:6',
    'raises', '  Placed  src/Modules/Orders/Bootstrap.Modules.Orders/Domain/OrderEvents.cs:5  -> OrderPlaced',
    'handles', '  nothing',
  ]);
  assert.deepEqual(flow(model, 'Shipped'), []);
  assert.deepEqual(whoHandles(model, 'Shipped'), []);
  assert.deepEqual(events(model, 'Shipping'), []);
});

test('the CLI exits 1 when nothing matches and 2 without a query', () => {
  const ask = (...args) => spawnSync(process.execPath, [ASK, ...args, '--model', FIXTURE], { encoding: 'utf8' });
  assert.equal(ask('flow', 'OrderPlaced').status, 0);
  assert.equal(ask('flow', 'Shipped').status, 1);
  assert.equal(ask('flow').status, 2);
});

test('the events diagram goes from the endpoint to the side effects', () => {
  const mmd = eventsMermaid(model);
  assert.match(mmd, /ep_POST__api_orders__orderId_guid__place --> de_Placed/);
  assert.match(mmd, /de_Placed -- "outbox orders\.OutboxMessages" --> ie_OrderPlaced/);
  assert.match(mmd, /ie_OrderPlaced --> h_Billing_InvoiceOrder/);
  assert.match(mmd, /h_Billing_InvoiceOrder -\. mail \.-> fx_mail_SMTP/);
  assert.equal(mmd.match(/^ {2}subgraph /gm).length, mmd.match(/^ {2}end$/gm).length);
  assert.doesNotMatch(mmd, /GET \/api\/orders/);
});

test('the context map shows the upstream, the downstream, the pattern and the Published Language', () => {
  const mmd = contextMapMermaid(model);
  assert.match(mmd, /Orders\["Orders bounded context<br\/>upstream, Published Language"\]/);
  assert.match(mmd, /Billing\["Billing bounded context<br\/>downstream of Orders, AntiCorruptionLayer"\]/);
  assert.match(mmd, /Orders -- "U to D, AntiCorruptionLayer: Bootstrap\.Modules\.Orders\.Contracts \(OrderPlaced\)" --> Billing/);
});

test('the LikeC4 model nests the modules in the host and the database in its server', () => {
  const c4 = likeC4(model);
  assert.match(c4, /api = container 'api' \{[\s\S]*Orders = component 'Orders'/);
  assert.match(c4, /sql = database 'sql' \{[\s\S]*db = database 'db'/);
  assert.match(c4, /bootstrap\.api\.Orders -\[async\]-> bootstrap\.api\.Billing 'OrderPlaced through the outbox \(AntiCorruptionLayer\)'/);
  assert.match(c4, /bootstrap\.api\.Billing -> bootstrap\.smtp 'mail over SMTP'/);
  assert.match(c4, /bootstrap\.api\.Orders -> bootstrap\.sql\.db 'schema orders'/);
});

test('a decision governs a module through its modules list or a scope glob, and superseded ones do not count', () => {
  const decision = (id, status, modules, scope) => ({ file: `docs/decisions/2026-12-05-${id}.md`, data: { id, title: id, status, modules, scope } });
  const facts = { ...model, modules: model.modules.map(({ decisions: _, ...m }) => m) };
  const files = ['src/Modules/Orders/Bootstrap.Modules.Orders/OrdersModule.cs', 'src/Modules/Billing/Bootstrap.Modules.Billing/Handlers/InvoiceOrder.cs'];
  const governed = withDecisions(facts, [
    decision('by-module', 'accepted', ['Billing'], ['docs/x.md']),
    decision('by-scope', 'accepted', [], ['src/Modules/Orders/**']),
    decision('old', 'superseded', ['Orders'], ['src/**']),
  ], files);
  assert.deepEqual(governed.modules.map((m) => [m.name, m.decisions]), [['Billing', ['by-module']], ['Orders', ['by-scope']]]);
  assert.deepEqual(governed.decisions.map((d) => d.id), ['by-module', 'by-scope']);
});

test('the catalog has a domain and a service per module, and each event with its schema', async () => {
  const dir = mkdtempSync(join(tmpdir(), 'catalog-'));
  try {
    await writeCatalog(model, dir);
    for (const file of ['domains/Orders/index.mdx', 'services/Bootstrap.Modules.Billing/index.mdx', 'events/OrderPlaced/schema.json', 'containers/billing-schema/index.mdx'])
      assert.ok(existsSync(join(dir, file)), file);
    const billing = readFileSync(join(dir, 'services/Bootstrap.Modules.Billing/index.mdx'), 'utf8');
    assert.match(billing, /receives:\n {2}- id: OrderPlaced/);
    assert.match(billing, /\[Billing sends invoices by mail\]\(\.\.\/\.\.\/\.\.\/decisions\/2026-12-05-billing-by-mail\.md\)/);
    assert.equal(JSON.parse(readFileSync(join(dir, 'events/OrderPlaced/schema.json'), 'utf8')).title, 'OrderPlaced');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('the AsyncAPI document has a channel per event, a send for its owner and a receive per handling module, and is valid', () => {
  const document = asyncApi(model);
  assert.deepEqual(asyncApiProblems(document), []);
  assert.equal(document.asyncapi, '3.0.0');
  assert.equal(document.servers, undefined);
  assert.match(document.info.description, /There is no broker/);
  assert.equal(document.channels.OrderPlaced.address, 'Bootstrap.Modules.Orders.Contracts.OrderPlaced');
  assert.match(document.channels.OrderPlaced.description, /^Rows of orders\.OutboxMessages /);
  assert.deepEqual(Object.entries(document.operations).map(([id, o]) => [id, o.action, o.tags[0].name]),
    [['Orders.send.OrderPlaced', 'send', 'Orders'], ['Billing.receive.OrderPlaced', 'receive', 'Billing']]);
  assert.match(document.operations['Billing.receive.OrderPlaced'].description, /InvoiceOrder \(src\/.*InvoiceOrder\.cs:14\).*billing\.InboxMessages/);
  assert.equal(document.components.schemas.OrderPlaced, model.integrationEvents[0].schema);
  assert.notDeepEqual(asyncApiProblems({ ...document, operations: { x: { action: 'publish' } } }), []);
});

test('an OpenAPI document with a broken reference is refused', async () => {
  const document = { openapi: '3.1.1', info: { title: 'x', version: '1' }, paths: { '/a': { get: { responses: { 200: { $ref: '#/components/responses/none' } } } } } };
  assert.notDeepEqual(await openApiProblems(document), []);
  assert.deepEqual(await openApiProblems({ ...document, paths: {} }), []);
});

test('the catalog attaches the OpenAPI document to a module with endpoints and the AsyncAPI one to each module with events', async () => {
  const dir = mkdtempSync(join(tmpdir(), 'catalog-'));
  try {
    await writeCatalog(model, dir, { openApi: '{"openapi":"3.1.1"}\n', asyncApi: '{"asyncapi":"3.0.0"}\n' });
    const service = (name) => readFileSync(join(dir, `services/Bootstrap.Modules.${name}/index.mdx`), 'utf8');
    assert.match(service('Orders'), /specifications:\n {2}- type: openapi\n {4}path: openapi\.json\n[\s\S]*- type: asyncapi\n {4}path: asyncapi\.json/);
    assert.doesNotMatch(service('Billing'), /type: openapi/);
    assert.match(service('Billing'), /type: asyncapi/);
    assert.deepEqual(JSON.parse(readFileSync(join(dir, 'services/Bootstrap.Modules.Orders/openapi.json'), 'utf8')), { openapi: '3.1.1' });
    assert.ok(!existsSync(join(dir, 'services/Bootstrap.Modules.Billing/openapi.json')));
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

const CONTEXT = {
  files: [
    'src/Modules/Orders/Bootstrap.Modules.Orders/OrdersModule.cs', 'src/Modules/Orders/Bootstrap.Modules.Orders.Contracts/OrderPlaced.cs',
    'src/Modules/Billing/Bootstrap.Modules.Billing/BillingModule.cs', 'tests/Bootstrap.Modules.Orders.FunctionalTests/OrderTests.cs',
    'tests/Bootstrap.UnitTests/Orders/OrderTests.cs', 'tests/Bootstrap.UnitTests/Messaging/OutboxTests.cs',
  ],
  openApi: { paths: { '/api/orders/{orderId}/place': { post: { operationId: 'PlaceOrder' } } } },
};
const moduleNamed = (name) => model.modules.find((m) => m.name === name);

test('a module\'s context names its folders, events, endpoints, neighbours and decisions, in a fixed key order', () => {
  const orders = moduleContext(model, moduleNamed('Orders'), CONTEXT);
  assert.deepEqual(Object.keys(orders),
    ['module', 'paths', 'tests', 'schema', 'tables', 'publishes', 'subscribes', 'domain-events', 'endpoints', 'depends-on', 'used-by', 'decisions', 'generated-by']);
  assert.deepEqual(orders.paths, ['src/Modules/Orders/Bootstrap.Modules.Orders.Contracts/', 'src/Modules/Orders/Bootstrap.Modules.Orders/']);
  assert.deepEqual(orders.tests, ['tests/Bootstrap.Modules.Orders.FunctionalTests/', 'tests/Bootstrap.UnitTests/Orders/']);
  assert.deepEqual(orders.publishes, ['OrderPlaced']);
  assert.deepEqual(orders['domain-events'], ['Placed']);
  assert.deepEqual(orders.endpoints, ['GET /api/orders', 'POST /api/orders/{orderId:guid}/place PlaceOrder']);
  assert.deepEqual(orders['used-by'], ['Billing AntiCorruptionLayer']);
  assert.deepEqual(orders['depends-on'], []);
  assert.equal(orders['generated-by'], 'scripts/model.mjs');
  assert.equal(contextPath(moduleNamed('Orders')), 'src/Modules/Orders/CONTEXT.md');
  assert.equal(moduleContext(model, { ...moduleNamed('Orders'), summary: 'Takes orders.' }, CONTEXT).summary, 'Takes orders.');
});

test('a module that publishes nothing has empty lists, its handlers under subscribes and no test folder it does not have', () => {
  const billing = moduleContext(model, moduleNamed('Billing'), CONTEXT);
  assert.deepEqual([billing.publishes, billing.endpoints, billing['domain-events'], billing['used-by'], billing.tests], [[], [], [], [], []]);
  assert.deepEqual(billing.subscribes, ['OrderPlaced InvoiceOrder']);
  assert.deepEqual(billing['depends-on'], ['Orders AntiCorruptionLayer']);
  assert.deepEqual(billing.decisions, ['billing-by-mail']);
  const text = contextMarkdown(model, moduleNamed('Billing'), CONTEXT);
  assert.match(text, /^It doesn't publish integration events\.$/m);
  assert.match(text, /^It doesn't map endpoints\.$/m);
  assert.match(text, /^- `OrderPlaced` from Orders, handled by `InvoiceOrder`: /m);
  assert.match(text, /\[Billing sends invoices by mail\]\(\.\.\/\.\.\/\.\.\/docs\/decisions\/2026-12-05-billing-by-mail\.md\)/);
});

test('every list of a context is sorted, whatever the order of the model', () => {
  const reversed = Object.fromEntries(Object.entries(model).map(([key, value]) => [key, Array.isArray(value) ? value.toReversed() : value]));
  for (const module of model.modules) {
    const data = moduleContext(model, module, CONTEXT);
    assert.deepEqual(moduleContext(reversed, module, { ...CONTEXT, files: CONTEXT.files.toReversed() }), data);
    for (const [key, value] of Object.entries(data)) if (Array.isArray(value) && key !== 'endpoints') assert.deepEqual(value, value.toSorted(), key);
    assert.equal(contextMarkdown(reversed, module, CONTEXT), contextMarkdown(model, module, CONTEXT));
  }
});

test('the frontmatter of a CONTEXT.md reads back with the decisions\' reader, and the body says it is generated', () => {
  for (const module of [...model.modules, { ...moduleNamed('Orders'), summary: 'Takes orders: "placed", then paid.' }]) {
    const text = contextMarkdown(model, module, CONTEXT);
    const { data, body } = parseFrontmatter(text);
    assert.deepEqual(data, moduleContext(model, module, CONTEXT));
    assert.match(body, new RegExp(`^\\n# ${module.name}\\n\\nGenerated by \`scripts/model\\.mjs\` .* Do not edit it by hand`));
    assert.ok(text.endsWith('\n') && !text.endsWith('\n\n'));
    assert.doesNotMatch(text, /\.cs:\d+/);
  }
});
