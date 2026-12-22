// スクリーンショットに赤枠・番号・矢印を重ねる。座標は画像ピクセル（ウィンドウ左上が原点）。
// <figure data-ann='[{"r":[x,y,w,h],"n":1,"b":[bx,by]}]'> の形で指定する。
//   r: 囲む矩形  n: 番号バッジ  b: バッジ中心（矩形の外に置くと矢印が付く。省略時は矩形の左上）
const NS = 'http://www.w3.org/2000/svg';
const RED = '#d9261c';

function el(name, attrs) {
  const e = document.createElementNS(NS, name);
  for (const k in attrs) e.setAttribute(k, attrs[k]);
  return e;
}

// 点(px,py)から矩形 r に一番近い点
function nearest([x, y, w, h], px, py) {
  return [Math.min(Math.max(px, x), x + w), Math.min(Math.max(py, y), y + h)];
}

function draw(fig, idx) {
  const img = fig.querySelector('img');
  const frame = fig.querySelector('.frame');
  frame.querySelector('svg')?.remove();
  const W = img.naturalWidth, H = img.naturalHeight;
  const s = W / img.clientWidth; // 表示px→画像px
  const sw = 3 * s, rad = 13 * s;
  const svg = el('svg', { viewBox: `0 0 ${W} ${H}` });
  const mid = `arrow${idx}`;
  const defs = el('defs', {});
  const m = el('marker', { id: mid, viewBox: '0 0 10 10', refX: 8, refY: 5, markerWidth: 4, markerHeight: 4, orient: 'auto-start-reverse' });
  m.appendChild(el('path', { d: 'M0,0 L10,5 L0,10 z', fill: RED }));
  defs.appendChild(m);
  svg.appendChild(defs);

  for (const a of JSON.parse(fig.dataset.ann)) {
    const [x, y, w, h] = a.r;
    const pad = 3 * s;
    svg.appendChild(el('rect', { x: x - pad, y: y - pad, width: w + 2 * pad, height: h + 2 * pad, rx: 4 * s, fill: 'rgba(217,38,28,.08)', stroke: RED, 'stroke-width': sw }));
    const [bx, by] = a.b ?? [x - pad, y - pad];
    if (a.b) {
      const [tx, ty] = nearest([x - pad, y - pad, w + 2 * pad, h + 2 * pad], bx, by);
      const d = Math.hypot(tx - bx, ty - by);
      if (d > rad) {
        const sx = bx + (tx - bx) / d * rad, sy = by + (ty - by) / d * rad;
        svg.appendChild(el('line', { x1: sx, y1: sy, x2: tx, y2: ty, stroke: RED, 'stroke-width': sw, 'marker-end': `url(#${mid})` }));
      }
    }
    if (a.n != null) {
      svg.appendChild(el('circle', { cx: bx, cy: by, r: rad, fill: RED, stroke: '#fff', 'stroke-width': 1.5 * s }));
      const t = el('text', { x: bx, y: by + 5.5 * s, 'text-anchor': 'middle', fill: '#fff', 'font-size': 16 * s, 'font-weight': 'bold', 'font-family': 'sans-serif' });
      t.textContent = a.n;
      svg.appendChild(t);
    }
  }
  frame.appendChild(svg);
}

document.querySelectorAll('figure[data-ann]').forEach((fig, i) => {
  const img = fig.querySelector('img');
  const go = () => draw(fig, i);
  img.complete ? go() : img.addEventListener('load', go);
  addEventListener('resize', go);
});

// ヘッダの簡易メニュー。ページを足したら、ここと index.html の目次の両方に追加する。
const MENU = [
  ['目次', 'index.html'],
  ['機能一覧', 'feature-list.html'],
  ['日々の業務', [
    ['受注を登録する', 'order-entry.html'],
    ['売上を登録する', 'sales-entry.html'],
    ['納品書をまとめて発行する', 'delivery-note-bulk.html'],
    ['コピー機の売上を取り込む', 'copier-csv-import.html'],
    ['入金を登録する', 'receipt-entry.html'],
    ['都度請求の入金を登録する', 'detail-receipt.html'],
    ['都度取引で消費税を伝票ごとに計算する', 'oneoff-slip-tax.html'],
    ['得意先の残高を調べる', 'customer-ledger.html']]],
  ['請求・締め', [
    ['請求を締める', 'billing-closing.html'],
    ['明細請求書を発行する', 'detail-invoice.html'],
    ['月次締めをする', 'monthly-closing.html']]],
  ['分析', [
    ['売上・粗利を分析する', 'sales-analysis.html'],
    ['クエリを実行する', 'master-query.html']]],
  ['管理者', [
    ['請求の締めを解除する', 'billing-release.html'],
    ['月次締めを解除する', 'monthly-release.html'],
    ['自社情報を登録する', 'master-company.html'],
    ['社員を登録する', 'master-employee.html'],
    ['メニューを編集する', 'master-menu.html'],
    ['消費税率を登録する', 'master-tax.html'],
    ['商品をExcelから取り込む', 'master-product-import.html']]],
  ['マスタ登録', [
    ['銀行口座を登録する', 'master-bank.html'],
    ['入金方法を登録する', 'master-deposit-method.html'],
    ['プリンタを設定する', 'master-printer.html'],
    ['仕入先を登録する', 'master-supplier.html'],
    ['商品を登録する', 'master-product.html'],
    ['得意先を登録する', 'master-customer.html'],
    ['得意先ごとの単価を設定する', 'master-price.html'],
    ['仕入先ごとの原価を設定する', 'master-supplier-cost.html'],
    ['コピー機を登録する', 'master-copier.html']]],
  ['よくある質問', 'faq.html'],
];

(() => {
  const header = document.querySelector('header.site');
  if (!header) return;
  const here = location.pathname.split('/').pop() || 'index.html';
  const link = ([text, href]) => `<a href="${href}"${href === here ? ' class="here"' : ''}>${text}</a>`;
  const nav = document.createElement('nav');
  nav.className = 'menu';
  nav.innerHTML = MENU.map(m => Array.isArray(m[1])
    ? `<div class="grp${m[1].some(([, h]) => h === here) ? ' here' : ''}"><button type="button">${m[0]} ▾</button><div class="drop">${m[1].map(link).join('')}</div></div>`
    : link(m)).join('');
  header.appendChild(nav);
})();
