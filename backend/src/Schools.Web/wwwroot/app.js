// The little the dashboard does in the browser: its pages are plain forms.

// Opens the "who teaches the subject" window filled from the pressed cell:
// data-target is a section or a whole grade, data-subject and data-teacher what it holds now.
function openAssign(cell) {
    const dialog = document.getElementById('assign');
    const form = dialog.querySelector('form');
    form.elements['Assign.Target'].value = cell.dataset.target;
    if (cell.dataset.subject) form.elements['Assign.SubjectId'].value = cell.dataset.subject;
    form.elements['Assign.TeacherId'].value = cell.dataset.teacher || '';
    dialog.showModal();
}

// "Cancel" in a window: closes it when the browser opened it; when the server
// showed it again after a refused entry, the link itself leads back to the page.
function closeModal(link) {
    const dialog = link.closest('dialog');
    if (!dialog.matches(':modal')) return true;
    dialog.close();
    return false;
}

// Opens the "app account" window for the teacher whose row button was pressed.
function openAccount(button) {
    const dialog = document.getElementById('new-account');
    dialog.querySelector('[name="Account.TeacherId"]').value = button.dataset.teacher;
    dialog.showModal();
}

// Opens the student window: empty for a new student, or filled from the pressed
// row's button (data-id, data-name, data-number, data-born, data-gender, data-room).
function openStudent(button) {
    const dialog = document.getElementById('student');
    const form = dialog.querySelector('form');
    const data = button ? button.dataset : {};
    const set = (name, value) => { form.elements[name].value = value || ''; };
    set('Input.StudentId', data.id);
    set('Input.FullName', data.name);
    set('Input.StudentNumber', data.number);
    set('Input.BornOn', data.born);
    set('Input.Gender', data.gender);
    if (data.room) set('Input.ClassRoomId', data.room);
    for (const name of ['Input.GuardianName', 'Input.Relation', 'Input.GuardianPhone', 'Input.GuardianEmail', 'Input.GuardianPassword']) set(name, '');
    dialog.querySelector('details.optional').open = false;
    dialog.querySelector('.error')?.remove();
    document.getElementById('student-title').textContent = button ? 'تعديل طالب' : 'طالب جديد';
    dialog.showModal();
}

// Opens a page's add/edit window. With a row's button it fills the window from the
// button's data-edit (field name to value) to change that row; without one it is
// emptied for a new row. The heading says which, from its data-add / data-edit words.
function openForm(dialogId, button) {
    const dialog = document.getElementById(dialogId);
    const form = dialog.querySelector('form');
    form.reset();
    // Hidden ids are not put back by reset: a new row starts with none.
    for (const field of form.elements) if (field.type === 'hidden' && /Id$/.test(field.name) && field.name !== '_handler') field.value = '';
    const data = button ? JSON.parse(button.dataset.edit) : {};
    for (const [name, value] of Object.entries(data)) if (form.elements[name]) form.elements[name].value = value;
    // It is a change when the row it was opened from gave it an id; otherwise it is a new row,
    // even when a cell handed it a few values to start with.
    const editing = [...form.elements].some(field => field.type === 'hidden' && /Id$/.test(field.name) && field.value);
    form.classList.toggle('editing', editing);
    dialog.querySelector('.error')?.remove();
    const heading = dialog.querySelector('h2');
    if (heading && heading.dataset.add) heading.textContent = editing ? heading.dataset.edit : heading.dataset.add;
    dialog.showModal();
}

// The timetable: a lesson is dragged to another cell, of the same day or another.
// The drop fills the page's hidden form with the lesson and the cell, and sends it;
// the server moves the lesson, or swaps it with the one already there.
document.addEventListener('dragstart', event => {
    const lesson = event.target.closest ? event.target.closest('.lesson-card') : null;
    if (!lesson) return;
    event.dataTransfer.setData('text/plain', lesson.dataset.id);
    event.dataTransfer.effectAllowed = 'move';
    lesson.classList.add('dragging');
});
document.addEventListener('dragend', event => {
    if (event.target.classList) event.target.classList.remove('dragging');
    document.querySelectorAll('#timetable td.over').forEach(cell => cell.classList.remove('over'));
});
document.addEventListener('dragover', event => {
    const cell = event.target.closest ? event.target.closest('#timetable td[data-day]') : null;
    if (!cell) return;
    event.preventDefault();
    document.querySelectorAll('#timetable td.over').forEach(other => { if (other !== cell) other.classList.remove('over'); });
    cell.classList.add('over');
});
document.addEventListener('drop', event => {
    const cell = event.target.closest ? event.target.closest('#timetable td[data-day]') : null;
    const id = event.dataTransfer.getData('text/plain');
    if (!cell || !id) return;
    event.preventDefault();
    // Dropped back where it was: nothing to do.
    if (cell.querySelector('.lesson-card[data-id="' + id + '"]')) return;
    const form = document.getElementById('move-form');
    form.elements['Move.SlotId'].value = id;
    form.elements['Move.Day'].value = cell.dataset.day;
    form.elements['Move.Period'].value = cell.dataset.period;
    form.requestSubmit();
});
