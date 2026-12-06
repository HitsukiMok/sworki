// FR-04 job post form (FE-S1-03): shift rows, address and minimum-shifts toggles. Vanilla JS.
(function () {
  var form = document.getElementById('job-form');
  if (!form) return;

  var rows = document.getElementById('shift-rows');
  var template = document.getElementById('shift-template');
  var addressGroup = document.getElementById('address-group');
  var addressInput = addressGroup.querySelector('input');
  var minGroup = document.getElementById('minshifts-group');

  // Keep Shifts[i].* names sequential so MVC model binding reads every row.
  function reindex() {
    var all = rows.querySelectorAll('[data-shift-row]');
    all.forEach(function (row, i) {
      row.querySelectorAll('[data-field]').forEach(function (el) {
        var field = el.getAttribute('data-field');
        el.name = 'Shifts[' + i + '].' + field;
        if (field === 'ShiftId') return;
        el.id = 'shift-' + field.toLowerCase() + '-' + i;
        var label = el.parentElement.querySelector('label');
        if (label) label.htmlFor = el.id;
      });
      // The last remaining row cannot be removed: BE-S1-04 needs at least one shift.
      row.querySelector('[data-remove-shift]').disabled = all.length === 1;
    });
  }

  document.getElementById('add-shift').addEventListener('click', function () {
    rows.appendChild(template.content.cloneNode(true));
    reindex();
    rows.lastElementChild.querySelector('select').focus();
  });

  rows.addEventListener('click', function (e) {
    var btn = e.target.closest('[data-remove-shift]');
    if (!btn) return;
    btn.closest('[data-shift-row]').remove();
    reindex();
  });

  // FR-04-AC2: On-site shows the address and makes it required; Remote hides it.
  function syncWorkMode() {
    var checked = form.querySelector('[data-workmode]:checked');
    var remote = checked && checked.value === 'Remote';
    addressGroup.hidden = remote;
    addressInput.required = !remote;
  }

  // Min_Shifts only applies to Flexible jobs.
  function syncSchedule() {
    var checked = form.querySelector('[data-schedule]:checked');
    minGroup.hidden = !(checked && checked.value === 'Flexible');
  }

  form.querySelectorAll('[data-workmode]').forEach(function (r) { r.addEventListener('change', syncWorkMode); });
  form.querySelectorAll('[data-schedule]').forEach(function (r) { r.addEventListener('change', syncSchedule); });

  syncWorkMode();
  syncSchedule();
  reindex();
})();
