// =========================================================
// SignalR: one live connection per tab, used for notifications and board updates
// =========================================================
(() => {
  'use strict';

  const config = document.getElementById('appConfig');
  if (!config || !window.signalR) return;

  const liveDot = document.getElementById('liveStatus');
  function setLive(state, title) {
    if (!liveDot) return;
    liveDot.dataset.state = state;
    liveDot.title = title;
  }

  const connection = new signalR.HubConnectionBuilder()
    .withUrl(config.dataset.hubUrl)
    .withAutomaticReconnect()   // tries again after 0, 2, 10 and 30 seconds
    .build();

  // Reloads the bell (unread count + list) from NotificationsController.Bell
  async function refreshBell() {
    const response = await fetch(config.dataset.bellUrl, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
    if (!response.ok) return;
    const current = document.getElementById('notificationBell');
    if (current) current.outerHTML = await response.text();
  }

  // The server calls this with Clients.User(userId).SendAsync("notification", ...)
  connection.on('notification', (notification) => {
    TeamNest.toast(notification.message);
    refreshBell();
  });

  const reconnectHandlers = [];
  connection.onreconnecting(() => setLive('connecting', 'Reconnecting to live updates…'));
  connection.onreconnected(() => {
    setLive('on', 'Live updates on');
    reconnectHandlers.forEach((handler) => handler());   // e.g. the board rejoins its group
    refreshBell();
  });
  connection.onclose(() => setLive('off', 'Live updates are off. Refresh the page to reconnect.'));

  const ready = connection.start()
    .then(() => {
      setLive('on', 'Live updates on');
      return connection;
    })
    .catch((error) => {
      console.warn('SignalR could not connect:', error);
      setLive('off', 'Live updates are off. The app still works; refresh to see changes.');
      return null;
    });

  // "Mark all as read" inside the bell dropdown
  document.addEventListener('click', async (event) => {
    if (!event.target.closest('[data-mark-all-read]')) return;
    try {
      await TeamNest.post(config.dataset.markReadUrl);
      await refreshBell();
    } catch (error) {
      TeamNest.toast(error.message, 'error');
    }
  });

  // Shared with page scripts like board.js
  TeamNest.hub = {
    connection,
    ready,   // a Promise that gives the connection (or null if it failed)
    onReconnected: (handler) => reconnectHandlers.push(handler),
    refreshBell
  };
})();
