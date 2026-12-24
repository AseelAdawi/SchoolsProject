// The little the dashboard does in the browser: its pages are plain forms.

// Dashboard forms normally submit a full page request. Keep the user at the
// section they were working on instead of taking them back to the top after
// a filter, class selection, save, or other form action.
const dashboardScrollKey = 'schools-dashboard-scroll-position';
let pendingDashboardTarget = null;

function isDashboardPage() {
    return document.querySelector('.shell') !== null;
}

function rememberDashboardScroll(target = pendingDashboardTarget) {
    if (!isDashboardPage()) return;
    const content = document.querySelector('.content');
    sessionStorage.setItem(dashboardScrollKey, JSON.stringify({
        path: location.pathname,
        top: window.scrollY || document.scrollingElement?.scrollTop || document.documentElement.scrollTop || 0,
        contentTop: content?.scrollTop || 0,
        target: target || null,
        savedAt: Date.now(),
    }));
}

function actionTarget(element) {
    const explicit = element?.closest?.('[data-scroll-target]')?.dataset.scrollTarget;
    if (explicit) return explicit;
    const link = element?.closest?.('a[href*="#"]');
    if (link?.hash) return link.hash;
    const section = element?.closest?.('section, .card, dialog');
    if (!section) return null;
    if (section.id) return `#${section.id}`;
    const heading = section.querySelector('h1, h2, h3');
    const title = heading?.textContent?.trim();
    return title ? `@heading:${encodeURIComponent(title)}` : null;
}

function targetElement(target) {
    if (!target) return null;
    if (target === '@top') return document.body;
    try {
        if (target.startsWith('#')) return document.getElementById(decodeURIComponent(target.slice(1)));
        if (target.startsWith('@heading:')) {
            const title = decodeURIComponent(target.slice('@heading:'.length));
            const heading = [...document.querySelectorAll('h1, h2, h3')]
                .find(item => item.textContent.trim() === title);
            return heading?.closest('section, .card, dialog') || heading || null;
        }
    } catch { return null; }
    return null;
}

function restoreDashboardScroll() {
    const raw = sessionStorage.getItem(dashboardScrollKey);
    if (!raw) return;

    sessionStorage.removeItem(dashboardScrollKey);
    let state;
    try { state = JSON.parse(raw); } catch { return; }
    if (state.path !== location.pathname || Date.now() - state.savedAt > 15000) return;

    const top = Math.max(0, Number(state.top) || 0);
    const contentTop = Math.max(0, Number(state.contentTop) || 0);
    const target = location.hash || state.target;
    const restore = () => {
        const destination = targetElement(target);
        if (destination) {
            destination.scrollIntoView({ block: 'start', inline: 'nearest', behavior: 'auto' });
            return;
        }
        const maxTop = Math.max(0, document.documentElement.scrollHeight - window.innerHeight);
        const restoredTop = Math.min(top, maxTop);
        window.scrollTo({ top: restoredTop, left: 0, behavior: 'auto' });
        if (document.scrollingElement) document.scrollingElement.scrollTop = restoredTop;
        document.documentElement.scrollTop = restoredTop;
        document.body.scrollTop = restoredTop;
        const content = document.querySelector('.content');
        if (content) content.scrollTop = contentTop;
    };
    // Wait for the page layout to settle, including sections that were opened
    // by the selected query value.
    requestAnimationFrame(() => requestAnimationFrame(restore));
    setTimeout(restore, 80);
    setTimeout(restore, 250);
    setTimeout(restore, 500);
    setTimeout(restore, 1000);
}

history.scrollRestoration = 'manual';
window.addEventListener('pagehide', () => rememberDashboardScroll(pendingDashboardTarget), true);
document.addEventListener('click', event => {
    const target = actionTarget(event.target);
    if (!target) return;
    pendingDashboardTarget = target;
    rememberDashboardScroll(target);
}, true);
document.addEventListener('submit', event => {
    if (event.target instanceof HTMLFormElement) {
        pendingDashboardTarget = actionTarget(event.target);
        rememberDashboardScroll(pendingDashboardTarget);
    }
}, true);

// Some dashboard filters use `form.submit()` from an onchange handler. That
// native call skips the submit event, so remember the position at the change
// event as well.
document.addEventListener('change', event => {
    const field = event.target;
    if (field instanceof HTMLSelectElement && (field.getAttribute('onchange') || '').includes('submit')) {
        pendingDashboardTarget = actionTarget(field);
        rememberDashboardScroll(pendingDashboardTarget);
    }
}, true);

window.addEventListener('pageshow', restoreDashboardScroll);
window.addEventListener('hashchange', () => {
    const destination = targetElement(location.hash);
    if (destination) destination.scrollIntoView({ block: 'start', inline: 'nearest', behavior: 'auto' });
});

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

// Gives clear feedback while the browser downloads an Excel export.
function showExportFeedback(form) {
    let toast = document.getElementById('export-toast');
    if (!toast) {
        toast = document.createElement('div');
        toast.id = 'export-toast';
        toast.className = 'feedback-toast';
        toast.setAttribute('role', 'status');
        toast.setAttribute('aria-live', 'polite');
        document.body.appendChild(toast);
    }
    const scope = form.elements['scope']?.value;
    const selected = scope === 'school'
        ? form.elements['scope']?.selectedOptions[0]
        : scope === 'grade'
            ? form.elements['gradeId']?.selectedOptions[0]
            : form.elements['classRoomId']?.selectedOptions[0];
    const count = selected?.dataset.count ?? form.dataset.schoolCount;
    toast.textContent = count !== undefined && count !== ''
        ? 'تم تصدير ' + count + ' طالبًا بنجاح'
        : 'تم تجهيز ملف Excel للتنزيل';
    toast.classList.add('show');
    clearTimeout(window.exportToastTimer);
    window.exportToastTimer = setTimeout(() => toast.classList.remove('show'), 4500);
    return true;
}

// Opens the "app account" window for the teacher whose row button was pressed.
function openAccount(button) {
    const dialog = document.getElementById('new-account');
    dialog.querySelector('[name="Account.TeacherId"]').value = button.dataset.teacher;
    dialog.showModal();
}

// Opens the student window: empty for a new student, or filled from the pressed
// row's button (data-id, data-name, data-number, data-born, data-gender, data-room, data-bus, data-busfee).
function openStudent(button) {
    const dialog = document.getElementById('student');
    const form = dialog.querySelector('form');
    const data = button ? button.dataset : {};
    const set = (name, value) => { form.elements[name].value = value || ''; };
    set('Input.StudentId', data.id);
    set('Input.FullName', data.name);
    set('Input.StudentNumber', data.number);
    set('Input.NationalId', data.nationalid);
    set('Input.Phone', data.phone);
    set('Input.Address', data.address);
    set('Input.BornOn', data.born);
    set('Input.Gender', data.gender);
    if (data.room) set('Input.ClassRoomId', data.room);
    form.elements['Input.HasSibling'].checked = data.sibling === 'true';
    const siblingSelect = form.elements['Input.SiblingStudentIds'];
    if (siblingSelect) {
        const selectedSiblings = new Set((data.siblings || '').split(',').filter(Boolean));
        [...siblingSelect.options].forEach(option => {
            option.disabled = Boolean(data.id) && option.value === data.id;
            option.selected = selectedSiblings.has(option.value);
        });
    }
    form.elements['Input.BusSubscribed'].checked = data.bus === 'true';
    set('Input.BusFee', data.busfee);
    set('Input.BusZoneId', data.buszone);
    if (button) set('Input.TuitionFeeOverride', data.tuition);
    else if (form.elements['Input.ClassRoomId'].value) setStudentGradeFee(form.elements['Input.ClassRoomId']);
    toggleBusFields(form.elements['Input.BusSubscribed']);
    toggleSiblingFields(form.elements['Input.HasSibling']);
    for (const name of ['Input.GuardianName', 'Input.Relation', 'Input.GuardianPhone', 'Input.GuardianEmail', 'Input.GuardianPassword']) set(name, '');
    dialog.querySelector('details.optional').open = false;
    dialog.querySelector('.error')?.remove();
    document.getElementById('student-title').textContent = button ? 'تعديل طالب' : 'طالب جديد';
    dialog.showModal();
}

function toggleSiblingFields(check) {
    const fields = check?.form?.querySelector('#sibling-fields');
    if (fields) fields.hidden = !check.checked;
    if (!check.checked) {
        const select = check?.form?.elements['Input.SiblingStudentIds'];
        if (select) [...select.options].forEach(option => { option.selected = false; });
    }
}

// A bus zone supplies the default fare; the administrator can still edit the fare afterward.
function setBusFareFromZone(select) {
    const option = select.options[select.selectedIndex];
    const fare = option?.dataset.fare || '';
    const input = select.form?.querySelector('[name="Input.BusFee"]');
    if (input && fare !== '') {
        input.value = fare;
        input.dispatchEvent(new Event('input', { bubbles: true }));
    }
}

function toggleBusFields(check) {
    const fields = check?.form?.querySelector('#bus-fields');
    if (fields) fields.hidden = !check.checked;
    if (!check.checked) {
        const zone = check?.form?.elements['Input.BusZoneId'];
        const fee = check?.form?.elements['Input.BusFee'];
        if (zone) zone.value = '';
        if (fee) fee.value = '';
    }
}

function toggleAttendanceReason(control) {
    const row = control?.closest('tr');
    const details = row?.querySelector('.attendance-absence-details');
    if (!details) return;
    const absent = row.querySelector('input[name$=".State"][value="1"]')?.checked;
    details.hidden = !absent;
    if (!absent) {
        const reason = details.querySelector('select');
        const note = details.querySelector('input');
        if (reason) reason.value = '0';
        if (note) note.value = '';
    }
}

function setStudentGradeFee(select) {
    const option = select.options[select.selectedIndex];
    const input = select.form?.elements['Input.TuitionFeeOverride'];
    if (!input) return;
    const raw = Number(option?.dataset.fee || '');
    if (!Number.isFinite(raw)) { input.value = ''; return; }
    const hasSibling = select.form?.elements['Input.HasSibling']?.checked;
    const discount = Number(option?.dataset.siblingDiscount || '0');
    const value = hasSibling && Number.isFinite(discount) ? raw * (1 - discount / 100) : raw;
    input.value = value.toFixed(2).replace(/\.00$/, '');
}

function openInstallmentModal() {
    const dialog = document.getElementById('installment-modal');
    if (dialog && !dialog.open) dialog.showModal();
}

function openAutoInstallmentModal() {
    const dialog = document.getElementById('auto-installment-modal');
    if (dialog && !dialog.open) dialog.showModal();
}

function openPaymentModal(button) {
    const dialog = document.getElementById('payment-modal');
    const form = dialog?.querySelector('form');
    if (!dialog || !form) return;
    form.elements['Payment.Id'].value = '';
    form.elements['Payment.InstallmentId'].value = button.dataset.installment || '';
    form.elements['Payment.Kind'].value = button.dataset.kind || '1';
    form.elements['Payment.Amount'].value = '';
    form.elements['Payment.Note'].value = '';
    form.elements['Payment.IsRecorded'].checked = true;
    dialog.querySelector('h2').textContent = 'إضافة دفعة';
    if (!dialog.open) dialog.showModal();
}

function togglePaymentRow(button) {
    const row = button.closest('tr')?.nextElementSibling;
    if (!row) return;
    row.hidden = !row.hidden;
    button.textContent = row.hidden ? '⌄' : '⌃';
    button.setAttribute('aria-expanded', String(!row.hidden));
}

function editSchoolFee() {
    const view = document.getElementById('school-fee-view');
    const form = document.getElementById('school-fee-form');
    if (!view || !form) return;
    view.hidden = true;
    form.hidden = false;
    form.querySelector('[name="SchoolFinance.SeatReservationFee"]')?.focus();
}

function cancelSchoolFeeEdit() {
    const view = document.getElementById('school-fee-view');
    const form = document.getElementById('school-fee-form');
    if (!view || !form) return;
    form.hidden = true;
    view.hidden = false;
}

function editSeatFee() {
    const view = document.getElementById('seat-fee-view');
    const editor = document.getElementById('seat-fee-editor');
    if (!view || !editor) return;
    view.hidden = true;
    editor.hidden = false;
    editor.querySelector('input')?.focus();
}

// Opens a page's add/edit window. With a row's button it fills the window from the
// button's data-edit (field name to value) to change that row; without one it is
// emptied for a new row. The heading says which, from its data-add / data-edit words.
function openForm(dialogId, button) {
    const dialog = document.getElementById(dialogId);
    const form = dialog.querySelector('form');
    form.reset();
    // Hidden ids are not put back by reset: a new row starts with none.
    for (const field of form.elements) if (field.type === 'hidden' && /Id$/.test(field.name)
        && !field.name.startsWith('Auto.Subjects[') && field.name !== '_handler') field.value = '';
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
