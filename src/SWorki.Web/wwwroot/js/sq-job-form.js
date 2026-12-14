// Shared helpers for the SideQuest job forms (Post a shift, Edit listing). FR-04, FE-S1-03.
window.SqJobForm = (function () {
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

  return { skills: skills };
})();
