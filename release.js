'use strict';

// Os links de instalação são estáticos. A resposta da API só enriquece a página.
(() => {
  const repo = 'https://github.com/Mar-ce-lo01/Vitra';
  const api = 'https://api.github.com/repos/Mar-ce-lo01/Vitra/releases/latest';
  const filename = 'Vitra-Setup-x64.exe';
  const clean = value => typeof value === 'string' ? value.trim() : '';

  function field(name, value) {
    if (!value) return;
    for (const node of document.querySelectorAll('[data-field="' + name + '"]')) {
      node.textContent = value;
      node.hidden = false;
      if (node.parentElement.matches('.release-name')) node.parentElement.hidden = false;
    }
    for (const row of document.querySelectorAll('[data-requires="' + name + '"]')) {
      row.hidden = false;
    }
  }

  function notice(message) {
    const el = document.querySelector('.notice');
    if (el) {
      el.textContent = message;
      el.hidden = false;
    }
  }

  // Não interpretar HTML ou incorporar recursos de terceiros nas notas de versão.
  function addText(node, text) {
    const marks = /\[([^\]\n]+)\]\((https:\/\/[^\s)]+)\)|\*\*([^*\n]+)\*\*/g;
    let start = 0;
    for (const match of text.matchAll(marks)) {
      node.append(text.slice(start, match.index));
      const [, label, href, bold] = match;
      let child;
      if (bold) {
        child = document.createElement('strong');
        child.textContent = bold;
      } else {
        child = document.createElement('a');
        child.href = href;
        child.textContent = label;
        if (!child.href.startsWith(repo + '/')) child = document.createTextNode(label);
      }
      node.append(child);
      start = match.index + match[0].length;
    }
    node.append(text.slice(start));
  }

  function notes(body) {
    const panel = document.querySelector('#notes');
    if (!panel || !body) return;
    const link = document.querySelector('#notes-link');
    for (const part of body.replace(/\r/g, '').split(/\n{2,}/)) {
      const heading = /^#{1,6} +(.+)$/.exec(part);
      const block = document.createElement(heading ? 'h3' : 'p');
      addText(block, heading ? heading[1] : part.trim());
      panel.querySelector('div').append(block);
    }
    link.href = '#notes';
    link.setAttribute('aria-controls', 'notes');
    link.querySelector('svg').remove();
    function expand(open) {
      panel.hidden = !open;
      link.setAttribute('aria-expanded', String(open));
      link.textContent = open ? 'Ocultar histórico de alterações ↑' : 'Histórico de alterações ↓';
    }
    expand(location.hash === '#notes');
    link.addEventListener('click', event => {
      if (event.ctrlKey || event.metaKey || event.shiftKey) return;
      event.preventDefault();
      expand(panel.hidden);
    });
  }

  function verification(digest, size) {
    const panel = document.querySelector('#checksum');
    const hash = /^sha256:([0-9a-f]{64})$/i.exec(clean(digest))?.[1].toLowerCase();
    if (!panel || !hash) return;
    field('hash', hash);
    panel.hidden = false;
    if (!window.crypto?.subtle || !File.prototype.arrayBuffer) return;

    const picker = document.querySelector('#installer');
    const result = document.querySelector('output');
    document.querySelector('#local-check').hidden = false;
    picker.addEventListener('change', async () => {
      const file = picker.files[0];
      result.textContent = '';
      result.className = '';
      if (!file) return;
      if (size && file.size !== size) {
        result.className = 'error';
        result.textContent = 'O tamanho do arquivo difere do instalador desta versão.';
        return;
      }
      picker.disabled = true;
      result.textContent = 'Calculando SHA-256…';
      try {
        const buffer = await crypto.subtle.digest('SHA-256', await file.arrayBuffer());
        const actual = Array.from(new Uint8Array(buffer), b => b.toString(16).padStart(2, '0')).join('');
        result.classList.toggle('error', actual !== hash);
        result.textContent = actual === hash
          ? 'O SHA-256 coincide com o publicado para esta versão.'
          : 'O SHA-256 é diferente. Não execute o arquivo. Confira a versão e a origem do download.';
      } catch {
        result.textContent = 'Não foi possível ler o arquivo. Confira o SHA-256 pelo PowerShell.';
      } finally {
        picker.disabled = false;
      }
    });
  }

  function render(release) {
    const tag = clean(release?.tag_name);
    if (!tag || release.draft || release.prerelease) throw new Error('Versão indisponível');
    field('tag', tag);
    field('name', clean(release.name));
    const time = document.querySelector('time');
    const date = new Date(clean(release.published_at));
    if (time && Number.isFinite(date.valueOf())) {
      time.dateTime = date.toISOString();
      field('date', date.toLocaleDateString('pt-BR', {dateStyle:'long', timeZone:'America/Sao_Paulo'}));
    }
    notes(clean(release.body));

    const assets = Array.isArray(release.assets) ? release.assets : [];
    const asset = assets.find(item => item?.name === filename && (!item.state || item.state === 'uploaded'));
    const url = clean(asset?.browser_download_url);
    const expected = repo + '/releases/download/' + encodeURIComponent(tag) + '/' + filename;
    if (url !== expected) {
      notice('Não foi possível confirmar o instalador desta versão. Consulte as publicações no GitHub.');
      return;
    }
    field('url', url);
    const size = Number.isSafeInteger(asset.size) && asset.size > 0 ? asset.size : null;
    if (size) {
      const mb = (size / 1e6).toLocaleString('pt-BR', {maximumFractionDigits:2});
      field('size', size < 10000 ? '< 0,01 MB' : mb + ' MB');
    }
    verification(asset.digest, size);
  }

  async function load() {
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 8000);
    try {
      const response = await fetch(api, {
        signal: controller.signal,
        credentials: 'omit',
        redirect: 'error',
        referrerPolicy: 'no-referrer',
        cache: 'no-cache'
      });
      if (!response.ok) throw new Error('Falha na consulta');
      render(await response.json());
    } catch {
      notice('Detalhes da versão indisponíveis no momento. O link direto continua disponível.');
    } finally {
      clearTimeout(timeout);
    }
  }
  load();
})();
