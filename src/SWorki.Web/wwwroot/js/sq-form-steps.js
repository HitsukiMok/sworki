// Phone layout for the job forms (Post a shift, Edit listing).
// Wide screens show the two halves (.fpane--a / .fpane--b) side by side and this does nothing.
// On phones each half is one step with its own label (Figma "Post a shift (phone)" Step 1 / Step 2); the page scrolls if a step is tall.
(function () {
  var form = document.querySelector('form.card');
  if (!form || !form.querySelector('.fpane--b')) return;
  var phone = window.matchMedia('(max-width: 899px)');
  var panes = Array.prototype.slice.call(form.querySelectorAll('.fpane'));
  var fields = Array.prototype.slice.call(form.querySelectorAll('.fpane > :not(.fpane__step)'));
  var steps = [], cur = 0;

  function bad(el) {
    return el.matches('.is-invalid') || el.querySelector('.is-invalid, [aria-invalid="true"], .err:not([hidden])');
  }
  function show(n) {
    cur = Math.max(0, Math.min(n, steps.length - 1));
    // Hide the whole other pane (its padding and step label too), so both steps start at the same height.
    panes.forEach(function (p, i) { p.classList.toggle('is-off', i !== cur); });
    form.toggleAttribute('data-first', cur === 0);
    form.toggleAttribute('data-last', cur === steps.length - 1);
    window.scrollTo(0, 0);
  }
  function layout() {
    if (phone.matches === steps.length > 0) return; // only act when crossing the phone breakpoint (not on keyboard resizes)
    panes.forEach(function (p) { p.classList.remove('is-off'); });
    if (!phone.matches) { form.classList.remove('is-stepped'); steps = []; return; }
    form.classList.add('is-stepped');
    steps = panes.map(function (p) { return fields.filter(function (f) { return f.parentElement === p; }); });
    var start = 0;
    // After a failed save, open the first step that holds an error.
    for (var i = 0; i < steps.length; i++) if (steps[i].some(bad)) { start = i; break; }
    show(start);
  }
  form.addEventListener('click', function (e) {
    var b = e.target.closest('[data-step-go]');
    if (!b) return;
    show(cur + (b.getAttribute('data-step-go') === 'next' ? 1 : -1));
  });
  form.addEventListener('submit', function () {
    setTimeout(function () {
      if (!steps.length) return;
      for (var i = 0; i < steps.length; i++) if (steps[i].some(bad)) { show(i); break; }
    }, 0);
  });
  var t;
  window.addEventListener('resize', function () { clearTimeout(t); t = setTimeout(layout, 150); });
  if (document.readyState === 'complete') layout(); else window.addEventListener('load', layout);
})();
