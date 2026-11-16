const API = '/api/reminders';

const tbody = document.querySelector('#reminders tbody');
const rowTemplate = document.querySelector('#reminder-row');
const statusEl = document.querySelector('#status');
const addForm = document.querySelector('#add-form');
const editDialog = document.querySelector('#edit-dialog');
const editForm = document.querySelector('#edit-form');

// Formats dates in the browser's own locale and time zone.
const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });

// The reminders currently shown, by id, so the row buttons can find the whole reminder.
let remindersById = new Map();

/** Thrown by send() when the API answers 400; errors is { Title: ["..."], ... }. */
class ValidationError extends Error {
  constructor(errors) {
    super('Validation failed');
    this.errors = errors;
  }
}

/** Calls the API; returns the parsed JSON body, or null for 204 No Content. */
async function send(method, url, body) {
  const response = await fetch(url, {
    method,
    headers: body ? { 'Content-Type': 'application/json' } : {},
    body: body ? JSON.stringify(body) : undefined,
  });
  if (response.status === 400) {
    const problem = await response.json();
    throw new ValidationError(problem.errors ?? {});
  }
  if (!response.ok) {
    throw new Error(`${response.status} ${response.statusText}`);
  }
  return response.status === 204 ? null : response.json();
}

async function loadReminders() {
  statusEl.textContent = 'Loading…';
  try {
    const reminders = await send('GET', API);
    remindersById = new Map(reminders.map((r) => [r.id, r]));
    tbody.replaceChildren(...reminders.map(renderRow));
    statusEl.textContent = reminders.length === 0 ? 'No reminders yet.' : '';
  } catch (err) {
    statusEl.textContent = `Could not load reminders: ${err.message}`;
  }
}

function renderRow(reminder) {
  const row = rowTemplate.content.firstElementChild.cloneNode(true);
  const due = reminder.dueAt ? new Date(reminder.dueAt) : null;

  row.dataset.id = reminder.id;
  row.querySelector('.title').textContent = reminder.title;
  row.querySelector('.description').textContent = reminder.description ?? '';
  row.querySelector('.due').textContent = due ? dateFormat.format(due) : '—';
  row.querySelector('[data-action="toggle"]').textContent = reminder.completed ? 'Reopen' : 'Done';

  row.classList.toggle('completed', reminder.completed);
  row.classList.toggle('overdue', !reminder.completed && due !== null && due < new Date());
  return row;
}

// ----- Forms -----

/** Reads a reminder form into the JSON shape the API expects. */
function readForm(form) {
  const data = new FormData(form);
  const due = data.get('dueAt');
  return {
    title: data.get('title').trim(),
    description: data.get('description').trim() || null,
    dueAt: due ? new Date(due).toISOString() : null,
    completed: data.get('completed') === 'on',
  };
}

/** "2026-11-20T17:30:00Z" -> "2026-11-20T09:30", the local-time format datetime-local uses. */
function toLocalInput(iso) {
  if (!iso) return '';
  const d = new Date(iso);
  const pad = (n) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

function showErrors(form, err) {
  const messages = err instanceof ValidationError ? Object.values(err.errors).flat() : [err.message];
  form.querySelector('.errors').textContent = messages.join('\n');
}

function clearErrors(form) {
  form.querySelector('.errors').textContent = '';
}

addForm.addEventListener('submit', async (event) => {
  event.preventDefault();
  try {
    await send('POST', API, readForm(addForm));
    addForm.reset();
    clearErrors(addForm);
    await loadReminders();
  } catch (err) {
    showErrors(addForm, err);
  }
});

// ----- Row buttons (one listener for the whole table) -----

tbody.addEventListener('click', async (event) => {
  const button = event.target.closest('button[data-action]');
  if (!button) return;
  const reminder = remindersById.get(Number(button.closest('tr').dataset.id));

  try {
    switch (button.dataset.action) {
      case 'toggle':
        // PUT replaces every field, so send the whole reminder with completed flipped.
        await send('PUT', `${API}/${reminder.id}`, {
          title: reminder.title,
          description: reminder.description,
          dueAt: reminder.dueAt,
          completed: !reminder.completed,
        });
        break;
      case 'edit':
        openEditor(reminder);
        return;
      case 'delete':
        if (!confirm(`Delete "${reminder.title}"?`)) return;
        await send('DELETE', `${API}/${reminder.id}`);
        break;
    }
    await loadReminders();
  } catch (err) {
    statusEl.textContent = `Could not update "${reminder.title}": ${err.message}`;
  }
});

// ----- Edit dialog -----

function openEditor(reminder) {
  const fields = editForm.elements;
  fields.id.value = reminder.id;
  fields.title.value = reminder.title;
  fields.description.value = reminder.description ?? '';
  fields.dueAt.value = toLocalInput(reminder.dueAt);
  fields.completed.checked = reminder.completed;
  clearErrors(editForm);
  editDialog.showModal();
}

editForm.addEventListener('submit', async (event) => {
  event.preventDefault();
  try {
    await send('PUT', `${API}/${editForm.elements.id.value}`, readForm(editForm));
    editDialog.close();
    await loadReminders();
  } catch (err) {
    showErrors(editForm, err);
  }
});

document.querySelector('#edit-cancel').addEventListener('click', () => editDialog.close());
document.querySelector('#refresh').addEventListener('click', loadReminders);

loadReminders();