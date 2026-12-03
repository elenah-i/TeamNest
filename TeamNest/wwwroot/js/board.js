// =========================================================
// Task board: drag and drop (SortableJS), task modal (AJAX), live updates (SignalR)
// =========================================================
(() => {
  'use strict';

  const board = document.getElementById('board');
  if (!board) return;

  const projectId = Number(board.dataset.projectId);
  const myUserId = document.getElementById('appConfig')?.dataset.userId;
  const modalElement = document.getElementById('taskModal');
  const modalContent = document.getElementById('taskModalContent');
  const modal = modalElement ? bootstrap.Modal.getOrCreateInstance(modalElement) : null;
  const ajaxHeaders = { 'X-Requested-With': 'XMLHttpRequest' };

  let sortables = [];
  let dragging = false;
  let refreshWaiting = false;

  // ---------- 1. Redraw the columns from the server ----------
  async function refreshColumns() {
    // Never redraw while someone is dragging a card; do it right after the drop instead
    if (dragging) {
      refreshWaiting = true;
      return;
    }

    const response = await fetch(board.dataset.columnsUrl, { headers: ajaxHeaders });
    if (!response.ok) {
      TeamNest.toast('Couldn\'t refresh the board. Reload the page.', 'error');
      return;
    }

    board.innerHTML = await response.text();
    updateProgressText();
    initSortable();
  }

  function updateProgressText() {
    const columns = board.querySelector('.board-columns');
    const text = document.getElementById('boardProgressText');
    if (columns && text) {
      text.textContent = `${columns.dataset.done} of ${columns.dataset.total} tasks done`;
    }
  }

  // ---------- 2. Drag and drop ----------
  function initSortable() {
    sortables.forEach((sortable) => sortable.destroy());
    sortables = [...board.querySelectorAll('.task-list')].map((list) =>
      Sortable.create(list, {
        group: 'board',              // cards can move between all four columns
        animation: 150,
        filter: '.locked, .task-edit',   // locked cards can't be dragged; the edit button stays clickable
        preventOnFilter: false,
        ghostClass: 'task-ghost',
        chosenClass: 'task-chosen',
        onStart: () => { dragging = true; },
        onEnd: onDrop
      }));
  }

  async function onDrop(event) {
    dragging = false;

    if (event.from === event.to && event.oldIndex === event.newIndex) {
      if (refreshWaiting) {
        refreshWaiting = false;
        refreshColumns();
      }
      return;
    }

    const list = event.to;
    const request = {
      taskId: Number(event.item.dataset.taskId),
      projectId,
      status: Number(list.dataset.status),
      orderedIds: [...list.querySelectorAll('[data-task-id]')].map((card) => Number(card.dataset.taskId))
    };

    try {
      await TeamNest.postJson(board.dataset.moveUrl, request);
    } catch (error) {
      TeamNest.toast(error.message, 'error');   // the refresh below puts the card back
    }

    refreshWaiting = false;
    await refreshColumns();
  }

  // ---------- 3. "Only my tasks" (saved in Session on the server) ----------
  const mineOnly = document.getElementById('mineOnly');
  mineOnly?.addEventListener('change', async () => {
    const body = new FormData();
    body.append('enabled', mineOnly.checked);
    try {
      await TeamNest.post(mineOnly.dataset.url, body);
      await refreshColumns();
    } catch (error) {
      TeamNest.toast(error.message, 'error');
    }
  });

  // ---------- 4. New / edit task modal ----------
  function showForm(html) {
    modalContent.innerHTML = html;
    const form = modalContent.querySelector('form');
    if (form && window.jQuery) $.validator.unobtrusive.parse(form);
  }

  document.addEventListener('click', async (event) => {
    const trigger = event.target.closest('[data-task-form-url]');
    if (!trigger || !modal) return;

    const response = await fetch(trigger.dataset.taskFormUrl, { headers: ajaxHeaders });
    if (!response.ok) {
      TeamNest.toast('Couldn\'t open the task. It may have been deleted.', 'error');
      refreshColumns();
      return;
    }

    showForm(await response.text());
    modal.show();
  });

  modalElement?.addEventListener('shown.bs.modal', () => modalContent.querySelector('#Title')?.focus());

  modalContent?.addEventListener('submit', async (event) => {
    event.preventDefault();
    const form = event.target;
    if (window.jQuery && !$(form).valid()) return;

    const submitButton = form.querySelector('[type="submit"]');
    submitButton.disabled = true;
    try {
      const response = await fetch(form.action, { method: 'POST', body: new FormData(form), headers: ajaxHeaders });
      if (response.ok) {
        const data = await response.json();
        modal.hide();
        TeamNest.toast(data.message);
        await refreshColumns();
      } else if (response.status === 400) {
        showForm(await response.text());   // server-side validation errors
      } else {
        TeamNest.toast('Couldn\'t save the task. Try again.', 'error');
      }
    } finally {
      submitButton.disabled = false;
    }
  });

  modalContent?.addEventListener('click', async (event) => {
    const button = event.target.closest('[data-delete-task-url]');
    if (!button) return;
    if (!confirm('Delete this task? You can\'t undo this from the app.')) return;

    try {
      const data = await TeamNest.post(button.dataset.deleteTaskUrl);
      modal.hide();
      TeamNest.toast(data.message);
      await refreshColumns();
    } catch (error) {
      TeamNest.toast(error.message, 'error');
    }
  });

  // ---------- 5. Live updates from other people (SignalR) ----------
  TeamNest.hub?.ready.then(async (connection) => {
    if (!connection) return;

    const join = () => connection.invoke('JoinProject', projectId)
      .catch((error) => console.warn('Could not join board updates:', error));

    await join();
    TeamNest.hub.onReconnected(join);

    // The server calls this with Clients.Group("project-5").SendAsync("boardChanged", ...)
    connection.on('boardChanged', (change) => {
      if (change.projectId !== projectId) return;
      if (change.byUserId === myUserId) return;   // our own change: already refreshed
      if (change.message) TeamNest.toast(change.message);
      refreshColumns();
    });
  });

  initSortable();
})();
