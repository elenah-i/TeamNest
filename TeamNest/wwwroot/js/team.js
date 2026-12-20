// =========================================================
// Team page: Owner manages members (AJAX) and regenerates the invite code
// =========================================================
(() => {
  'use strict';

  const table = document.getElementById('teamTable');

  function formFor(values) {
    const body = new FormData();
    Object.entries(values).forEach(([key, value]) => body.append(key, value));
    return body;
  }

  // ---------- Change role: Admin <-> Member ----------
  table?.addEventListener('change', async (event) => {
    const select = event.target.closest('.role-select');
    if (!select) return;

    const row = select.closest('tr');
    select.disabled = true;
    try {
      const data = await TeamNest.post(table.dataset.roleUrl, formFor({ userId: row.dataset.userId, role: select.value }));
      select.dataset.current = select.value;
      TeamNest.toast(data.message);
    } catch (error) {
      select.value = select.dataset.current;   // put it back
      TeamNest.toast(error.message, 'error');
    } finally {
      select.disabled = false;
    }
  });

  // ---------- "Can invite" permission claim ----------
  table?.addEventListener('change', async (event) => {
    const toggle = event.target.closest('.invite-switch');
    if (!toggle) return;

    const row = toggle.closest('tr');
    toggle.disabled = true;
    try {
      const data = await TeamNest.post(table.dataset.permissionUrl, formFor({ userId: row.dataset.userId, enabled: toggle.checked }));
      TeamNest.toast(data.message);
    } catch (error) {
      toggle.checked = !toggle.checked;
      TeamNest.toast(error.message, 'error');
    } finally {
      toggle.disabled = false;
    }
  });

  // ---------- Remove from workspace ----------
  table?.addEventListener('click', async (event) => {
    const button = event.target.closest('.remove-member');
    if (!button) return;

    const row = button.closest('tr');
    if (!confirm(`Remove ${row.dataset.name} from this workspace? Their tasks will become unassigned.`)) return;

    button.disabled = true;
    try {
      const data = await TeamNest.post(table.dataset.removeUrl, formFor({ userId: row.dataset.userId }));
      row.classList.add('row-removing');
      setTimeout(() => row.remove(), 250);
      TeamNest.toast(data.message);
    } catch (error) {
      button.disabled = false;
      TeamNest.toast(error.message, 'error');
    }
  });

  // ---------- New invite code (Owner only) ----------
  document.getElementById('regenerateCode')?.addEventListener('click', async (event) => {
    const button = event.currentTarget;
    if (!confirm('Create a new invite code? The current code will stop working.')) return;

    button.disabled = true;
    try {
      const data = await TeamNest.post(button.dataset.url);
      const code = document.getElementById('teamInviteCode');
      if (code) code.textContent = data.code;
      TeamNest.toast(data.message);
    } catch (error) {
      TeamNest.toast(error.message, 'error');
    } finally {
      button.disabled = false;
    }
  });
})();
