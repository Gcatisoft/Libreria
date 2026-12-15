// Registra la app instalable y oculta el enlace "Instalar" cuando ya se abre como app.
if ('serviceWorker' in navigator) navigator.serviceWorker.register('/sw.js').catch(() => {});
if (matchMedia('(display-mode: standalone)').matches || navigator.standalone)
  document.querySelectorAll('.solo-navegador').forEach(e => e.style.setProperty('display', 'none', 'important'));
