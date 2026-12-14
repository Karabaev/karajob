let onMessage = null;

export function listen(page) {
  const opener = window.opener;
  if (!opener) return;

  onMessage = event => {
    if (event.source !== opener || event.data?.type !== 'karajob:page') return;

    page.invokeMethodAsync('OnPageReceived', event.data, event.origin);
  };
  window.addEventListener('message', onMessage);
  // The opener's origin is not known yet, and this message carries nothing to protect.
  opener.postMessage({ type: 'karajob:ready' }, '*');
}

export function stop() {
  window.removeEventListener('message', onMessage);
}
