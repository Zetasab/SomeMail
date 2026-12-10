(function () {
  var root = document.documentElement;
  root.classList.add('js');

  // Idioma: se guarda la elección del usuario
  var toggle = document.getElementById('langToggle');
  toggle.addEventListener('click', function () {
    var next = root.getAttribute('data-lang') === 'es' ? 'en' : 'es';
    root.setAttribute('data-lang', next);
    root.setAttribute('lang', next);
    try { localStorage.setItem('somemail-lang', next); } catch (e) {}
  });

  // Barra lateral o pestañas en la maqueta
  var app = document.getElementById('appMock');
  var buttons = app ? document.querySelectorAll('.layout-switch button') : [];
  buttons.forEach(function (btn) {
    btn.addEventListener('click', function () {
      var layout = btn.getAttribute('data-layout');
      if (app.getAttribute('data-layout') === layout) return;
      buttons.forEach(function (b) { b.classList.toggle('is-on', b === btn); });
      app.setAttribute('data-layout', layout);
      app.classList.remove('is-swapping');
      void app.offsetWidth;
      app.classList.add('is-swapping');
    });
  });

  var nav = document.querySelector('.nav');
  var onScroll = function () { nav.classList.toggle('is-scrolled', window.scrollY > 20); };
  window.addEventListener('scroll', onScroll, { passive: true });
  onScroll();

  var items = document.querySelectorAll('.reveal');
  if (!('IntersectionObserver' in window)) {
    items.forEach(function (el) { el.classList.add('is-in'); });
    return;
  }
  var io = new IntersectionObserver(function (entries) {
    entries.forEach(function (entry) {
      if (!entry.isIntersecting) return;
      var el = entry.target;
      // Escalonado suave entre elementos hermanos
      var siblings = Array.prototype.filter.call(el.parentNode.children, function (c) { return c.classList.contains('reveal'); });
      el.style.transitionDelay = Math.min(siblings.indexOf(el), 6) * 70 + 'ms';
      el.classList.add('is-in');
      io.unobserve(el);
      // Al terminar se quita la clase para que vuelvan las transiciones propias (hover)
      setTimeout(function () {
        el.classList.remove('reveal', 'is-in');
        el.style.transitionDelay = '';
      }, 1300);
    });
  }, { rootMargin: '0px 0px -8% 0px', threshold: 0.08 });
  items.forEach(function (el) { io.observe(el); });
})();
