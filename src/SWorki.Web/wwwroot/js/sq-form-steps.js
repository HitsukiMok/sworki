// Phone layout for the job forms (Post a shift, Edit listing).
// Wide screens show the two halves (.fpane--a / .fpane--b) side by side and this does nothing.
// On phones the fields are split into as many steps as needed so that each step fits the
// screen without the page scrolling and without shrinking anything.
(function () {
  var form = document.querySelector('form.card');
  if (!form || !form.querySelector('.fpane--b')) return;
  var phone = window.matchMedia('(max-width: 899px)');
  var label = form.querySelector('.fpane__step');
  var fields = Array.prototype.slice.call(form.querySelectorAll('.fpane > :not(.fpane__step)'));
  var steps = [], cur = 0;

  function bad(el) {
    return el.matches('.is-invalid') || el.querySelector('.is-invalid, [aria-invalid="true"], .err:not([hidden])');
  }
  function show(n) {
    cur = Math.max(0, Math.min(n, steps.length - 1));
    fields.forEach(function (f) { f.classList.toggle('is-off', steps[cur].indexOf(f) < 0); });
    form.toggleAttribute('data-first', cur === 0);
    form.toggleAttribute('data-last', cur === steps.length - 1);
    if (label) label.textContent = steps.length > 1 ? 'Step ' + (cur + 1) + ' of ' + steps.length : '';
    window.scrollTo(0, 0);
  }
  function layout() {
    var keep = steps.length ? steps[cur][0] : null;
    fields.forEach(function (f) { f.classList.remove('is-off'); });
    if (!phone.matches) { form.classList.remove('is-stepped'); steps = []; return; }
    form.classList.add('is-stepped');
    window.scrollTo(0, 0);
    var cs = getComputedStyle(form), gap = parseFloat(cs.rowGap) || 12;
    var actions = form.querySelector('.actions, .form-actions');
    var top = form.getBoundingClientRect().top + parseFloat(cs.paddingTop) + (label ? label.offsetHeight + gap : 0);
    var bottom = parseFloat(cs.paddingBottom) + actions.offsetHeight + gap + 16;
    var room = window.innerHeight - top - bottom;
    steps = [[]];
    var used = 0;
    fields.forEach(function (f) {
      var h = f.offsetHeight;
      // Fields hidden for now (e.g. "Minimum shifts" until Flexible is picked) stay with the field before them.
      if (h === 0) { steps[steps.length - 1].push(f); return; }
      if (steps[steps.length - 1].length && used + gap + h > room) { steps.push([]); used = 0; }
      used += (used ? gap : 0) + h;
      steps[steps.length - 1].push(f);
    });
    var start = 0;
    steps.forEach(function (s, i) { if (keep && s.indexOf(keep) >= 0) start = i; });
    // After a failed save, open the first step that holds an error.
    for (var i = 0; i < steps.length && !keep; i++) if (steps[i].some(bad)) { start = i; break; }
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
