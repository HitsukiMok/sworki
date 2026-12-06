// Shared helpers for the SideQuest job forms (Post a shift, Edit listing). FR-04, FE-S1-03.
window.SqJobForm = (function () {
  // "8:30 PM", "8:30pm", "8 PM" or "20:30" -> "20:30"; anything else -> null
  function parseTime(text) {
    var m = String(text || '').trim().toLowerCase().match(/^(\d{1,2})(?::(\d{2}))?\s*([ap])?\.?m?\.?$/);
    if (!m) return null;
    var h = parseInt(m[1], 10), min = m[2] ? parseInt(m[2], 10) : 0;
    if (min > 59) return null;
    if (m[3]) {
      if (h < 1 || h > 12) return null;
      if (m[3] === 'p' && h !== 12) h += 12;
      if (m[3] === 'a' && h === 12) h = 0;
    } else if (h > 23) {
      return null;
    }
    return (h < 10 ? '0' : '') + h + ':' + (min < 10 ? '0' : '') + min;
  }

  function hidden(parent, name, value) {
    var input = document.createElement('input');
    input.type = 'hidden'; input.name = name; input.value = value;
    parent.appendChild(input);
    return input;
  }

  // Skill chips backed by the seeded skill tags (SkillTagIds). The typed name must match a tag
  // from the datalist; each chip carries a hidden SkillTagIds input.
  function skills(o) {
    function find(name) {
      name = name.trim().toLowerCase();
      return Array.prototype.find.call(o.list.options, function (opt) { return opt.value.toLowerCase() === name; });
    }
    function has(id) { return !!o.box.querySelector('input[name="SkillTagIds"][value="' + id + '"]'); }
    function add() {
      var opt = find(o.input.value);
      if (!opt) { o.input.focus(); o.input.select(); return; }
      var id = opt.dataset.id;
      if (!has(id)) {
        var chip = o.chip(opt.value, id);
        hidden(chip, 'SkillTagIds', id);
        o.box.insertBefore(chip, o.before());
      }
      o.input.value = '';
      o.input.focus();
    }
    o.box.addEventListener('click', function (e) {
      if (e.target.closest(o.addButtons)) { add(); return; }
      var x = e.target.closest(o.removeButtons);
      if (x) x.parentElement.remove();
    });
    o.input.addEventListener('keydown', function (e) {
      if (e.key === 'Enter') { e.preventDefault(); add(); }
    });
    if (o.addOutside) {
      o.addOutside.addEventListener('click', function (e) { if (e.target.closest('button')) add(); });
    }
  }

  return { parseTime: parseTime, hidden: hidden, skills: skills };
})();
