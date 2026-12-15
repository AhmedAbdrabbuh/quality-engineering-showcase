// Loads the tenant's invoices. Tenant comes from ?tenant=..., default "demo".
const tenant = new URLSearchParams(location.search).get('tenant') || 'demo';
document.getElementById('tenant-name').textContent = tenant;
const status = document.getElementById('status');
const table = document.getElementById('invoices');
const money = (n) => '$' + Number(n).toFixed(2);

fetch('/api/invoices', { headers: { 'X-Tenant': tenant } })
  .then((r) => { if (!r.ok) throw new Error('HTTP ' + r.status); return r.json(); })
  .then((invoices) => {
    if (invoices.length === 0) { status.textContent = 'No invoices yet.'; return; }
    const body = table.querySelector('tbody');
    for (const i of invoices) {
      const row = document.createElement('tr');
      row.setAttribute('data-test', 'invoice-row');
      for (const [v, cls] of [[i.id, ''], [i.customer, ''], [money(i.subtotal), 'money'], [money(i.gst), 'money'], [money(i.total), 'money']]) {
        const td = document.createElement('td');
        td.textContent = v;              // textContent, never innerHTML: no script injection
        if (cls) td.className = cls;
        row.appendChild(td);
      }
      body.appendChild(row);
    }
    status.hidden = true;
    table.hidden = false;
  })
  .catch(() => {
    status.textContent = 'Could not load invoices. Please try again.';
    status.classList.add('error');
  });
