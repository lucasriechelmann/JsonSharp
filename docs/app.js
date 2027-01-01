(function () {
  const sidebarNav = document.getElementById('sidebarNav');
  const articleRoot = document.getElementById('articleRoot');
  const articleFooter = document.getElementById('articleFooter');
  const tocNav = document.getElementById('tocNav');
  const searchInput = document.getElementById('searchInput');
  const searchResults = document.getElementById('searchResults');
  const themeToggle = document.getElementById('themeToggle');
  const mobileMenuBtn = document.getElementById('mobileMenuBtn');
  const sidebar = document.getElementById('sidebar');

  const data = window.JSONSHARP_DOCS;
  const flatPages = [];
  const pageMap = new Map();

  for (const section of data.sections) {
    for (const page of section.pages) {
      page._section = section.title;
      flatPages.push(page);
      pageMap.set(page.id, page);
    }
  }

  function escapeHtml(str) {
    return String(str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;');
  }

  function highlightCode(code, lang) {
    const escaped = escapeHtml(code);
    if (lang === 'json' || lang === 'jsonc') {
      return escaped
        .replace(/(\/\/[^\n]*)/g, '<span class="tok-com">$1</span>')
        .replace(/(&quot;|")([^"&]+)(&quot;|")(\s*:)/g, '<span class="tok-key">"$2"</span>$4')
        .replace(/(:\s*)("[^"]*")/g, '$1<span class="tok-str">$2</span>')
        .replace(/\b(true|false|null)\b/g, '<span class="tok-kw">$1</span>')
        .replace(/(:\s*)(-?\d+(?:\.\d+)?)/g, '$1<span class="tok-num">$2</span>');
    }
    if (lang === 'csharp' || lang === 'cs') {
      return escaped
        .replace(/(\/\/[^\n]*)/g, '<span class="tok-com">$1</span>')
        .replace(/("[^"\n]*")/g, '<span class="tok-str">$1</span>')
        .replace(/\b(using|static|namespace|public|private|sealed|class|record|struct|interface|void|var|new|return|async|await|bool|int|float|double|string|true|false|null|if|else|foreach|in|ref|out|get|set|init|required)\b/g, '<span class="tok-kw">$1</span>');
    }
    return escaped.replace(/(#[^\n]*)/g, '<span class="tok-com">$1</span>');
  }

  function renderCodeTabs(tabs) {
    const uid = 'tabs_' + Math.random().toString(36).slice(2, 9);
    const buttons = tabs
      .map((t, idx) => `<button class="code-tab-btn${idx === 0 ? ' active' : ''}" data-group="${uid}" data-idx="${idx}">${escapeHtml(t.label)}</button>`)
      .join('');
    const panels = tabs
      .map((t, idx) => `<pre class="code-panel" data-group="${uid}" data-idx="${idx}" data-raw="${encodeURIComponent(t.code)}"${idx === 0 ? '' : ' style="display:none"'}><code>${highlightCode(t.code, t.lang)}</code></pre>`)
      .join('');

    return `
      <div class="code-tabs">
        <div class="code-tab-bar">
          <div class="code-tab-buttons">${buttons}</div>
          <button class="copy-btn" data-copy-group="${uid}">Copy</button>
        </div>
        ${panels}
      </div>`;
  }

  function renderSingleCode(label, lang, code) {
    return renderCodeTabs([{ label, lang, code }]);
  }

  function renderPropsTable(props) {
    if (!props || props.length === 0) return '';
    const rows = props
      .map((p) => `<tr><td><code>${escapeHtml(p[0])}</code></td><td><code>${escapeHtml(p[1])}</code></td><td>${p[2]}</td></tr>`)
      .join('');
    return `
      <h2 id="properties">Properties &amp; API</h2>
      <table>
        <thead><tr><th>Property / Method</th><th>Type</th><th>Description</th></tr></thead>
        <tbody>${rows}</tbody>
      </table>`;
  }

  function buildSidebar(activeId) {
    sidebarNav.innerHTML = data.sections
      .map((sec) => {
        const items = sec.pages
          .map((p) => {
            const badge = p.badge ? `<span class="nav-badge">${escapeHtml(p.badge)}</span>` : '';
            return `<a class="nav-item${p.id === activeId ? ' active' : ''}" href="#${p.id}">${escapeHtml(p.title)}${badge}</a>`;
          })
          .join('');
        return `<div class="nav-section"><div class="nav-section-title">${escapeHtml(sec.title)}</div>${items}</div>`;
      })
      .join('');
  }

  function renderPage(id) {
    const page = pageMap.get(id) || flatPages[0];
    buildSidebar(page.id);
    document.title = `${page.title} — JsonSharp Docs`;

    let html = `<div class="category-tag">${escapeHtml(page._section)}</div>`;
    html += `<h1>${escapeHtml(page.title)}</h1>`;
    if (page.lead) html += `<p class="lead">${page.lead}</p>`;

    if (page.html) {
      html += page.html;
    }

    if (page.blocks) {
      for (const b of page.blocks) {
        if (b.type === 'h2') html += `<h2 id="${b.id || b.text.toLowerCase().replace(/[^a-z0-9]+/g, '-')}">${escapeHtml(b.text)}</h2>`;
        else if (b.type === 'h3') html += `<h3>${escapeHtml(b.text)}</h3>`;
        else if (b.type === 'p') html += `<p>${b.html}</p>`;
        else if (b.type === 'ul') html += `<ul>${b.items.map((it) => `<li>${it}</li>`).join('')}</ul>`;
        else if (b.type === 'callout') html += `<div class="callout ${b.kind || ''}">${b.html}</div>`;
        else if (b.type === 'cards') {
          html += `<div class="card-grid">${b.items.map((c) => `<a class="info-card" href="${c.href || '#'}"><h4>${escapeHtml(c.title)}</h4><p>${c.desc}</p></a>`).join('')}</div>`;
        }
        else if (b.type === 'code') html += renderSingleCode(b.label || b.lang, b.lang, b.code);
        else if (b.type === 'tabs') html += renderCodeTabs(b.tabs);
        else if (b.type === 'table') {
          const head = b.headers.map((h) => `<th>${escapeHtml(h)}</th>`).join('');
          const body = b.rows.map((r) => `<tr>${r.map((c) => `<td>${c}</td>`).join('')}</tr>`).join('');
          html += `<table><thead><tr>${head}</tr></thead><tbody>${body}</tbody></table>`;
        }
      }
    }

    if (page.examples) {
      html += `<h2 id="examples">Usage Examples (JSONC, Pure C# &amp; Code-Behind)</h2>`;
      html += renderCodeTabs(page.examples);
    }

    if (page.props) {
      html += renderPropsTable(page.props);
    }

    articleRoot.innerHTML = html;

    // Build On-This-Page TOC
    const headings = articleRoot.querySelectorAll('h2[id]');
    tocNav.innerHTML = Array.from(headings)
      .map((h) => `<a href="#${page.id}" data-scroll="${h.id}">${escapeHtml(h.textContent)}</a>`)
      .join('') || '<span style="font-size:12px;color:var(--muted);">Overview</span>';

    tocNav.querySelectorAll('a[data-scroll]').forEach((a) => {
      a.addEventListener('click', (e) => {
        e.preventDefault();
        const target = document.getElementById(a.getAttribute('data-scroll'));
        if (target) target.scrollIntoView({ behavior: 'smooth', block: 'start' });
      });
    });

    // Prev / Next pager
    const idx = flatPages.findIndex((p) => p.id === page.id);
    const prev = idx > 0 ? flatPages[idx - 1] : null;
    const next = idx < flatPages.length - 1 ? flatPages[idx + 1] : null;
    articleFooter.innerHTML = `
      ${prev ? `<a class="pager-btn" href="#${prev.id}"><span class="pager-label">← Previous</span><span class="pager-title">${escapeHtml(prev.title)}</span></a>` : '<span></span>'}
      ${next ? `<a class="pager-btn" style="text-align:right" href="#${next.id}"><span class="pager-label">Next →</span><span class="pager-title">${escapeHtml(next.title)}</span></a>` : '<span></span>'}
    `;

    wireCodeControls();
    window.scrollTo({ top: 0, behavior: 'instant' });
    sidebar.classList.remove('open');
  }

  function wireCodeControls() {
    articleRoot.querySelectorAll('.code-tab-btn').forEach((btn) => {
      btn.addEventListener('click', () => {
        const g = btn.getAttribute('data-group');
        const idx = btn.getAttribute('data-idx');
        articleRoot.querySelectorAll(`.code-tab-btn[data-group="${g}"]`).forEach((b) => b.classList.toggle('active', b === btn));
        articleRoot.querySelectorAll(`.code-panel[data-group="${g}"]`).forEach((p) => {
          p.style.display = p.getAttribute('data-idx') === idx ? 'block' : 'none';
        });
      });
    });

    articleRoot.querySelectorAll('.copy-btn').forEach((btn) => {
      btn.addEventListener('click', async () => {
        const g = btn.getAttribute('data-copy-group');
        const activePanel = Array.from(articleRoot.querySelectorAll(`.code-panel[data-group="${g}"]`)).find((p) => p.style.display !== 'none');
        if (!activePanel) return;
        const raw = decodeURIComponent(activePanel.getAttribute('data-raw') || '');
        try {
          await navigator.clipboard.writeText(raw);
          btn.textContent = 'Copied ✓';
          setTimeout(() => (btn.textContent = 'Copy'), 1400);
        } catch {
          btn.textContent = 'Select & Copy';
        }
      });
    });
  }

  // Search
  function performSearch(q) {
    const query = q.trim().toLowerCase();
    if (!query) {
      searchResults.classList.add('hidden');
      return;
    }
    const matches = flatPages.filter((p) => {
      const hay = [
        p.title,
        p._section,
        p.lead || '',
        ...(p.props || []).flat(),
        ...(p.keywords || [])
      ].join(' ').toLowerCase();
      return hay.includes(query);
    }).slice(0, 12);

    if (matches.length === 0) {
      searchResults.innerHTML = '<div style="padding:10px;color:var(--muted);font-size:13px;">No matching docs found.</div>';
    } else {
      searchResults.innerHTML = matches
        .map((m) => `<a class="search-item" href="#${m.id}"><span class="search-item-title">${escapeHtml(m.title)}</span><span class="search-item-meta">${escapeHtml(m._section)} — ${escapeHtml((m.lead || '').replace(/<[^>]+>/g, '').slice(0, 90))}</span></a>`)
        .join('');
    }
    searchResults.classList.remove('hidden');
  }

  searchInput.addEventListener('input', () => performSearch(searchInput.value));
  document.addEventListener('click', (e) => {
    if (!e.target.closest('.search-wrap')) searchResults.classList.add('hidden');
  });
  searchResults.addEventListener('click', () => {
    searchResults.classList.add('hidden');
    searchInput.value = '';
  });
  document.addEventListener('keydown', (e) => {
    if (e.key === '/' && document.activeElement !== searchInput) {
      e.preventDefault();
      searchInput.focus();
    } else if (e.key === 'Escape') {
      searchResults.classList.add('hidden');
      searchInput.blur();
    }
  });

  // Theme toggle
  const savedTheme = localStorage.getItem('jsonsharp-docs-theme') || 'dark';
  document.documentElement.setAttribute('data-theme', savedTheme);
  themeToggle.textContent = savedTheme === 'dark' ? '☀️' : '🌙';
  themeToggle.addEventListener('click', () => {
    const cur = document.documentElement.getAttribute('data-theme');
    const next = cur === 'dark' ? 'light' : 'dark';
    document.documentElement.setAttribute('data-theme', next);
    localStorage.setItem('jsonsharp-docs-theme', next);
    themeToggle.textContent = next === 'dark' ? '☀️' : '🌙';
  });

  mobileMenuBtn.addEventListener('click', () => sidebar.classList.toggle('open'));

  function handleRoute() {
    const hash = (location.hash || '#overview').replace(/^#/, '');
    renderPage(hash || 'overview');
  }

  window.addEventListener('hashchange', handleRoute);
  handleRoute();
})();
