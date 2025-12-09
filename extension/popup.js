// Popup script for Chess Helper extension

// Browser API compatibility (Chrome vs Firefox)
const browserAPI = (typeof browser !== 'undefined') ? browser : chrome;

document.addEventListener('DOMContentLoaded', () => {
  const statusDiv = document.getElementById('status');
  const toggleBtn = document.getElementById('toggleBtn');

  let isEnabled = true;

  function updateUI() {
    toggleBtn.textContent = isEnabled ? 'Disable' : 'Enable';
    toggleBtn.className = isEnabled ? 'disable' : 'enable';
  }

  function showRefreshNeeded(tab) {
    statusDiv.innerHTML = '<b>Refresh needed</b><br><small>Click button below</small>';
    statusDiv.className = 'status disconnected';
    toggleBtn.textContent = 'Refresh Page';
    toggleBtn.className = 'enable';
    toggleBtn.onclick = () => {
      browserAPI.tabs.reload(tab.id);
      window.close();
    };
  }

  function showNotOnChess() {
    statusDiv.innerHTML = '<b>Go to chess.com</b><br><small>Open a game first</small>';
    statusDiv.className = 'status disconnected';
    toggleBtn.disabled = true;
    toggleBtn.style.opacity = '0.5';
  }

  // Get current tab
  browserAPI.tabs.query({ active: true, currentWindow: true }).then((tabs) => {
    const tab = tabs[0];

    if (!tab || !tab.url || !tab.url.includes('chess.com')) {
      showNotOnChess();
      return;
    }

    // Try to ping content script
    browserAPI.tabs.sendMessage(tab.id, { action: 'getStatus' })
      .then((response) => {
        if (response) {
          isEnabled = response.enabled;
          updateUI();
          if (response.hasBoard) {
            statusDiv.innerHTML = `<b>Board detected!</b><br><small>${response.pieceCount} pieces</small>`;
            statusDiv.className = 'status connected';
          } else {
            statusDiv.innerHTML = '<b>No board found</b><br><small>Start a game</small>';
            statusDiv.className = 'status disconnected';
          }

          // Set up toggle button
          toggleBtn.onclick = () => {
            isEnabled = !isEnabled;
            updateUI();
            browserAPI.tabs.sendMessage(tab.id, { action: 'toggle', enabled: isEnabled }).catch(() => {});
          };
        } else {
          showRefreshNeeded(tab);
        }
      })
      .catch(() => {
        // Content script not available
        showRefreshNeeded(tab);
      });
  }).catch(() => {
    showNotOnChess();
  });
});
