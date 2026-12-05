// The stylesheet and the inline script of the dashboard. The script only toggles `hidden` and attributes on
// what the generator already rendered: it writes no markup.
export const STYLE = `
    :where(*) { box-sizing: border-box; }
    [hidden] { display: none !important; }
    html { -webkit-text-size-adjust: 100%; scroll-padding-top: 72px; }
    body { margin: 0; background: var(--background); color: var(--foreground); font: 14px/1.6 ui-sans-serif, system-ui, sans-serif; }
    a { color: inherit; }
    :is(a, button, input, summary, iframe):focus-visible { outline: 2px solid var(--ring); outline-offset: 2px; border-radius: .375rem; }
    code { font: .8125rem/1.4 ui-monospace, SFMono-Regular, Menlo, monospace; overflow-wrap: anywhere; }
    .top { position: sticky; top: 0; z-index: 3; display: flex; align-items: center; gap: .75rem; height: 56px; padding: 0 max(16px, env(safe-area-inset-right)) 0 max(16px, env(safe-area-inset-left)); background: color-mix(in srgb, var(--background) 88%, transparent); backdrop-filter: blur(8px); border-bottom: 1px solid var(--border); }
    .brand { display: flex; align-items: center; gap: .5rem; font-weight: 600; text-decoration: none; }
    .mark { display: grid; place-items: center; width: 24px; height: 24px; border-radius: .375rem; background: var(--primary); color: var(--primary-foreground); font-size: .75rem; }
    .pill { display: inline-flex; align-items: center; gap: .5rem; min-width: 0; padding: .25rem .75rem; border: 1px solid var(--border); border-radius: 999px; background: var(--surface); font-size: .8125rem; color: var(--muted-foreground); text-decoration: none; white-space: nowrap; }
    .pill.worse { color: var(--danger); }
    .dot { flex: none; width: 8px; height: 8px; border-radius: 50%; background: var(--foreground); }
    .worse .dot { background: var(--danger); }
    .top .btn { flex: none; }
    .top .btn:first-of-type { margin-left: auto; }
    .btn { display: inline-flex; align-items: center; gap: .5rem; height: 36px; padding: 0 .875rem; border: 1px solid var(--border); border-radius: .375rem; background: var(--surface); color: var(--foreground); font: 500 .875rem/1 inherit; text-decoration: none; cursor: pointer; }
    .btn:hover { background: var(--border); }
    .btn.icon { width: 36px; padding: 0; justify-content: center; }
    .shell { display: grid; grid-template-columns: 220px minmax(0, 1fr); }
    .side { position: sticky; top: 56px; align-self: start; height: calc(100dvh - 56px); overflow-y: auto; padding: 1rem .75rem 1rem max(12px, env(safe-area-inset-left)); border-right: 1px solid var(--border); }
    .side ul { list-style: none; margin: 0; padding: 0; }
    .nav-group + .nav-group { margin-top: 1rem; }
    .nav-label { margin: 0 0 .25rem; padding: 0 .625rem; font-size: .75rem; color: var(--muted-foreground); }
    .side a { display: block; padding: .375rem .625rem; border-radius: .375rem; color: var(--muted-foreground); text-decoration: none; }
    .side a:hover { color: var(--foreground); }
    .side a[aria-current="page"] { background: var(--border); color: var(--foreground); font-weight: 500; }
    .main { min-width: 0; max-width: 1120px; padding: 1.75rem max(16px, env(safe-area-inset-right)) 3rem 28px; }
    html:not(.js) .view + .view { margin-top: 2.5rem; padding-top: 2rem; border-top: 1px solid var(--border); }
    h1 { outline: 0; margin: 0 0 .375rem; font-size: 1.5rem; line-height: 1.2; letter-spacing: -.02em; font-weight: 600; }
    h2 { margin: 2rem 0 .375rem; font-size: 1.0625rem; font-weight: 600; }
    h3 { margin: 0; font-size: .9375rem; font-weight: 600; }
    p { margin: 0 0 .75rem; }
    .intro { max-width: 72ch; margin-bottom: 1.25rem; color: var(--muted-foreground); }
    .intro code, td code, .intro a { color: var(--foreground); }
    .muted { color: var(--muted-foreground); }
    .small { font-size: .8125rem; }
    .danger { color: var(--danger); }
    .grid { display: grid; gap: 1rem; }
    .stats { grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); }
    .cards { grid-template-columns: repeat(auto-fit, minmax(230px, 1fr)); }
    .card { min-width: 0; padding: 1.25rem; background: var(--surface); border: 1px solid var(--border); border-radius: .75rem; box-shadow: 0 1px 2px color-mix(in srgb, var(--foreground) 6%, transparent); }
    .card > :last-child { margin-bottom: 0; }
    .card + .card, .card + h2 { margin-top: 1rem; }
    .grid > .card { margin-top: 0; }
    .label { margin: 0; font-size: .8125rem; color: var(--muted-foreground); }
    .value { margin: .25rem 0 0; font-size: 1.75rem; line-height: 1.3; font-weight: 600; letter-spacing: -.02em; font-variant-numeric: tabular-nums; }
    .value span { margin-left: .25rem; font-size: .875rem; font-weight: 400; letter-spacing: 0; color: var(--muted-foreground); }
    .stat .spark { margin: .5rem 0; }
    .link { display: block; text-decoration: none; transition: border-color .15s; }
    .link:hover { border-color: var(--input); }
    .link p { margin: .25rem 0 0; color: var(--muted-foreground); font-variant-numeric: tabular-nums; }
    .card-head { display: flex; align-items: baseline; justify-content: space-between; gap: .5rem; padding: 1rem 1.25rem .5rem; }
    .strip { display: flex; flex-wrap: wrap; gap: 1rem 1.75rem; }
    .strip p { margin: 0 0 .375rem; font-size: .75rem; color: var(--muted-foreground); }
    .strip ul, .legend { list-style: none; margin: 0; padding: 0; display: flex; flex-wrap: wrap; gap: 4px; }
    .sq { position: relative; display: block; width: 24px; height: 24px; border: 1.5px solid var(--foreground); border-radius: 4px; background: var(--foreground); }
    .sq.mode-report { border-style: dashed; border-color: var(--muted-foreground); background: transparent; }
    .sq.gap::after { content: ""; position: absolute; inset: 0; width: 6px; height: 6px; margin: auto; border-radius: 50%; background: var(--muted-foreground); }
    .sq.failed { border-color: var(--danger); background: var(--danger); }
    a.sq:hover { opacity: .7; }
    .legend { gap: .375rem 1.25rem; margin-top: 1.25rem; font-size: .8125rem; color: var(--muted-foreground); }
    .legend li { display: flex; align-items: center; gap: .5rem; }
    .legend .sq { width: 14px; height: 14px; border-radius: 3px; }
    .legend .sq.gap::after { width: 4px; height: 4px; }
    .list { margin: 0; padding-left: 1.25rem; }
    .list li { margin: .25rem 0; }
    .filters { display: none; flex-wrap: wrap; align-items: center; gap: .5rem; margin: 0 0 1rem; }
    .js .filters { display: flex; }
    .filters input { width: min(100%, 260px); height: 36px; padding: 0 .75rem; border: 1px solid var(--input); border-radius: .375rem; background: var(--surface); color: inherit; font: inherit; }
    .chip { height: 28px; padding: 0 .75rem; border: 1px solid var(--border); border-radius: 999px; background: var(--surface); color: var(--muted-foreground); font: inherit; font-size: .8125rem; cursor: pointer; }
    .chip:hover { color: var(--foreground); }
    .chip[aria-pressed="true"] { border-color: var(--primary); background: var(--primary); color: var(--primary-foreground); }
    .shown { margin-left: auto; font-size: .8125rem; color: var(--muted-foreground); font-variant-numeric: tabular-nums; }
    .table { padding: 0; overflow-x: auto; }
    table { width: 100%; border-collapse: collapse; }
    th, td { padding: .625rem 1.25rem; border-bottom: 1px solid var(--border); text-align: left; vertical-align: top; white-space: nowrap; }
    th { font-size: .75rem; font-weight: 500; color: var(--muted-foreground); }
    tbody tr:last-child td { border-bottom: 0; }
    td:first-child, td.wrap { white-space: normal; min-width: 9rem; }
    td:first-child { min-width: 12rem; }
    td.wide { min-width: 16rem; }
    td small { display: block; color: var(--muted-foreground); }
    td.num, th.num { text-align: right; font-variant-numeric: tabular-nums; }
    tr.worse td { color: var(--danger); }
    .tag { display: inline-block; margin: 0 .25rem .25rem 0; padding: 0 .5rem; border: 1px solid var(--border); border-radius: .375rem; background: var(--background); font-size: .8125rem; white-space: nowrap; }
    a.tag { text-decoration: none; }
    a.tag:hover { border-color: var(--input); }
    .tag.mode-report { border-style: dashed; }
    .spark { display: block; overflow: visible; }
    td .spark { margin-left: auto; }
    .spark-line { fill: none; stroke: var(--foreground); stroke-width: 1.5; }
    .spark-floor { fill: none; stroke: var(--muted-foreground); stroke-width: 1; stroke-dasharray: 3 2; }
    .spark-end { fill: var(--foreground); }
    .embed { margin-top: 1rem; }
    .embed iframe { display: block; width: 100%; height: 75vh; border: 1px solid var(--border); border-radius: .75rem; background: var(--surface); }
    .actions { display: flex; flex-wrap: wrap; gap: .5rem; margin: 1rem 0 0; }
    details { border-top: 1px solid var(--border); }
    summary { padding: .625rem 0; cursor: pointer; }
    summary small { margin-left: .5rem; color: var(--muted-foreground); }
    .steps { list-style: none; margin: 0 0 .75rem; padding: 0 0 0 1rem; }
    .steps li { margin: .125rem 0; color: var(--muted-foreground); }
    .kw { display: inline-block; min-width: 3.25rem; color: var(--foreground); font: 600 .8125rem/1.4 ui-monospace, SFMono-Regular, Menlo, monospace; }
    .steps .table { margin: .375rem 0 .5rem 3.25rem; border: 1px solid var(--border); border-radius: .375rem; }
    .steps table { width: auto; }
    .steps th, .steps td { padding: .25rem .75rem; min-width: 0; }
    pre { margin: .375rem 0 .5rem 3.25rem; overflow-x: auto; font: .8125rem/1.5 ui-monospace, SFMono-Regular, Menlo, monospace; }
    .bars { list-style: none; margin: 0; padding: 0; display: grid; gap: .5rem; }
    .bars li { display: grid; grid-template-columns: minmax(0, 17rem) minmax(0, 1fr) 4ch; align-items: center; gap: .75rem; }
    .bar { height: 8px; border-radius: 4px; background: var(--border); }
    .bar span { display: block; min-width: 2px; height: 100%; border-radius: 4px; background: var(--foreground); }
    .bars .num { text-align: right; font-variant-numeric: tabular-nums; }
    footer { margin-top: 3rem; padding-top: 1.25rem; border-top: 1px solid var(--border); font-size: .8125rem; color: var(--muted-foreground); }
    @media (max-width: 800px) {
      .shell { display: block; }
      html { scroll-padding-top: 120px; }
      .side { z-index: 2; display: flex; gap: .25rem; height: auto; padding: .5rem max(16px, env(safe-area-inset-right)) .5rem max(16px, env(safe-area-inset-left)); overflow-x: auto; border-right: 0; border-bottom: 1px solid var(--border); background: var(--background); scrollbar-width: none; }
      .nav-group, .side ul { display: flex; flex: none; gap: .25rem; }
      .nav-group + .nav-group { margin-top: 0; }
      .nav-label { display: none; }
      .side a { white-space: nowrap; }
      .main { padding: 1.25rem max(16px, env(safe-area-inset-right)) 3rem max(16px, env(safe-area-inset-left)); }
      .pill code { display: none; }
      .filters input { width: 100%; font-size: 16px; }
      th, td { padding: .625rem .75rem; }
      td:first-child, td.wrap, td.wide { min-width: 11rem; }
      .bars li { grid-template-columns: minmax(0, 9rem) minmax(0, 1fr) 4ch; }
      .steps .table { margin-left: 0; }
    }
    @media (prefers-reduced-motion: reduce) { :where(*) { transition: none !important; scroll-behavior: auto !important; } }`;

export const SCRIPT = `
    (() => {
      const root = document.documentElement;
      root.classList.add('js');
      const views = [...document.querySelectorAll('[data-view]')];
      const links = [...document.querySelectorAll('.side a')];
      const route = (moved) => {
        const name = location.hash.slice(1);
        const view = views.find((one) => one.id === name) ?? views[0];
        for (const one of views) one.hidden = one !== view;
        for (const link of links) {
          if (link.hash === '#' + view.id) {
            link.setAttribute('aria-current', 'page');
            link.scrollIntoView({ block: 'nearest', inline: 'nearest' });
          } else link.removeAttribute('aria-current');
        }
        for (const frame of view.querySelectorAll('iframe[data-src]')) {
          if (!frame.getAttribute('src')) frame.setAttribute('src', frame.dataset.src);
          frame.parentElement.hidden = false;
        }
        document.title = view.dataset.title + ' - Bootstrap';
        scrollTo(0, 0);
        if (moved) view.querySelector('h1').focus({ preventScroll: true });
      };
      addEventListener('hashchange', () => route(true));
      route(false);

      for (const scope of document.querySelectorAll('[data-filter]')) {
        const rows = [...scope.querySelectorAll('[data-row]')];
        const text = new Map(rows.map((row) => [row, row.textContent.toLowerCase()]));
        const search = scope.querySelector('input[type="search"]');
        const chips = [...scope.querySelectorAll('button[data-chip]')];
        const count = scope.querySelector('[data-count]');
        const apply = () => {
          const query = search ? search.value.trim().toLowerCase() : '';
          const picked = chips.filter((chip) => chip.getAttribute('aria-pressed') === 'true' && chip.dataset.chip).map((chip) => chip.dataset.chip);
          let shown = 0;
          for (const row of rows) {
            const tags = (row.dataset.tags ?? '').split(' ');
            const on = text.get(row).includes(query) && picked.every((tag) => tags.includes(tag));
            row.hidden = !on;
            if (on) shown += 1;
          }
          for (const group of scope.querySelectorAll('[data-group]')) group.hidden = !group.querySelector('[data-row]:not([hidden])');
          if (count) count.textContent = shown + ' of ' + rows.length + ' shown';
        };
        if (search) search.addEventListener('input', apply);
        for (const chip of chips) {
          chip.addEventListener('click', () => {
            for (const other of chips) if (other.dataset.set === chip.dataset.set) other.setAttribute('aria-pressed', String(other === chip));
            apply();
          });
        }
        apply();
      }

      const dark = () => (root.dataset.theme ?? (matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light')) === 'dark';
      document.getElementById('theme').addEventListener('click', () => { root.dataset.theme = dark() ? 'light' : 'dark'; });
    })();`;
