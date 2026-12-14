const state = {
  token: localStorage.getItem('eduflow_token') || null,
  user: JSON.parse(localStorage.getItem('eduflow_user') || 'null'),
  courses: [],
  enrollments: [],
  activeCourse: null,
  activeEnrollment: null
};

// --- Utilitário Anti-XSS (OWASP A03) ---
function escapeHtml(value) {
  return String(value ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

// --- Motor de Temas Personalizáveis ---
const themeSelector = document.getElementById('themeSelector');
const savedTheme = localStorage.getItem('eduflow_theme') || 'default';
document.documentElement.setAttribute('data-theme', savedTheme);
themeSelector.value = savedTheme;

themeSelector.addEventListener('change', (e) => {
  const theme = e.target.value;
  document.documentElement.setAttribute('data-theme', theme);
  localStorage.setItem('eduflow_theme', theme);
  showToast(`Tema alterado para: ${e.target.options[e.target.selectedIndex].text}`);
});

// --- Helpers de API (com suporte a RFC 7807 ProblemDetails) e UI ---
async function api(url, options = {}) {
  const headers = { ...(options.headers || {}) };
  if (options.body && !headers['Content-Type']) {
    headers['Content-Type'] = 'application/json';
  }
  if (state.token) {
    headers['Authorization'] = `Bearer ${state.token}`;
  }

  const res = await fetch(url, { ...options, headers });
  if (!res.ok) {
    const err = await res.json().catch(() => null);
    let message = `Erro HTTP ${res.status}`;
    if (err) {
      if (err.errors && typeof err.errors === 'object') {
        message = Object.values(err.errors).flat().join(' ');
      } else if (err.detail) {
        message = err.detail;
      } else if (err.error) {
        message = err.error;
      } else if (err.title) {
        message = err.title;
      }
    }
    throw new Error(message);
  }

  if (res.status === 204) return null;
  const contentType = res.headers.get('content-type') || '';
  return contentType.includes('application/json') ? res.json() : res.blob();
}

function showToast(message, type = 'info') {
  const container = document.getElementById('toastContainer');
  const el = document.createElement('div');
  el.className = `ava-surface shadow-lg rounded-xl px-4 py-3 text-sm border-l-4 ${
    type === 'error' ? 'border-red-500' : 'border-emerald-500'
  }`;
  el.textContent = message;
  container.appendChild(el);
  setTimeout(() => el.remove(), 4500);
}

// --- Autenticação (Login & Cadastro) ---
const loginForm = document.getElementById('loginForm');
const registerForm = document.getElementById('registerForm');
const showLoginModeBtn = document.getElementById('showLoginModeBtn');
const showRegisterModeBtn = document.getElementById('showRegisterModeBtn');

function toggleAuthMode(mode) {
  const isLogin = mode === 'login';
  loginForm.classList.toggle('hidden', !isLogin);
  registerForm.classList.toggle('hidden', isLogin);
  showLoginModeBtn.className = `${isLogin ? 'ava-btn-primary' : 'ava-surface'} px-4 py-1.5 rounded-lg text-xs font-semibold`;
  showRegisterModeBtn.className = `${!isLogin ? 'ava-btn-primary' : 'ava-surface'} px-4 py-1.5 rounded-lg text-xs font-semibold`;
}

showLoginModeBtn.addEventListener('click', () => toggleAuthMode('login'));
showRegisterModeBtn.addEventListener('click', () => toggleAuthMode('register'));

document.querySelectorAll('.quick-login-btn').forEach((btn) => {
  btn.addEventListener('click', async () => {
    toggleAuthMode('login');
    const email = btn.dataset.quickEmail;
    const password = btn.dataset.quickPass;
    document.getElementById('loginEmail').value = email;
    document.getElementById('loginPassword').value = password;
    await performLogin(email, password);
  });
});

loginForm.addEventListener('submit', async (e) => {
  e.preventDefault();
  await performLogin(
    document.getElementById('loginEmail').value,
    document.getElementById('loginPassword').value
  );
});

registerForm.addEventListener('submit', async (e) => {
  e.preventDefault();
  try {
    const data = await api('/api/auth/register', {
      method: 'POST',
      body: JSON.stringify({
        fullName: document.getElementById('registerFullName').value,
        email: document.getElementById('registerEmail').value,
        password: document.getElementById('registerPassword').value
      })
    });
    saveSession(data);
    registerForm.reset();
    showToast(`Conta criada com sucesso! Bem-vindo(a), ${data.fullName}!`);
    await initApp();
  } catch (err) {
    showToast(err.message, 'error');
  }
});

function saveSession(authData) {
  state.token = authData.token;
  state.user = authData;
  localStorage.setItem('eduflow_token', authData.token);
  localStorage.setItem('eduflow_user', JSON.stringify(authData));
}

async function performLogin(email, password) {
  try {
    const data = await api('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password })
    });
    saveSession(data);
    showToast(`Bem-vindo(a), ${data.fullName}!`);
    await initApp();
  } catch (err) {
    showToast(err.message, 'error');
  }
}

function performLogout() {
  localStorage.removeItem('eduflow_token');
  localStorage.removeItem('eduflow_user');
  state.token = null;
  state.user = null;
  state.activeCourse = null;
  state.activeEnrollment = null;
  document.getElementById('courseDetailPanel').classList.add('hidden');
  document.getElementById('editCoursePanel').classList.add('hidden');
  document.getElementById('lgpdPreview').classList.add('hidden');
  document.getElementById('authSection').classList.remove('hidden');
  document.getElementById('appSection').classList.add('hidden');
  const headerInfo = document.getElementById('userHeaderInfo');
  headerInfo.classList.add('hidden');
  headerInfo.classList.remove('flex');
}

document.getElementById('logoutBtn').addEventListener('click', performLogout);

// --- Inicialização ---
async function refreshUserHeader() {
  const me = await api('/api/auth/me');
  state.user = { ...state.user, ...me };
  localStorage.setItem('eduflow_user', JSON.stringify(state.user));
  document.getElementById('userBadgeRole').textContent = `${me.fullName} (${me.role})`;
  document.getElementById('userPointsBadge').textContent = `${me.points} pts`;
  document.getElementById('rectifyFullName').value = me.fullName || '';
  document.getElementById('rectifyEmail').value = me.email || '';
  return me;
}

async function initApp() {
  if (!state.token) return;
  try {
    const me = await refreshUserHeader();
    document.getElementById('authSection').classList.add('hidden');
    document.getElementById('appSection').classList.remove('hidden');
    const headerInfo = document.getElementById('userHeaderInfo');
    headerInfo.classList.remove('hidden');
    headerInfo.classList.add('flex');

    const isPrivileged = me.role === 'Admin' || me.role === 'Instructor';
    document.getElementById('tabReportsBtn').classList.toggle('hidden', !isPrivileged);
    document.getElementById('instructorCoursePanel').classList.toggle('hidden', !isPrivileged);
    document.getElementById('backupJsonBtn').classList.toggle('hidden', me.role !== 'Admin');
    document.getElementById('adminAuditPanel').classList.toggle('hidden', me.role !== 'Admin');

    await Promise.all([loadCourses(), loadPlugins()]);
    if (isPrivileged) await loadReports();
    if (me.role === 'Admin') await loadAuditLogs();
  } catch {
    performLogout();
  }
}

// --- Navegação por Tabs com ARIA ---
function showTab(tabName) {
  ['courses', 'reports', 'plugins'].forEach((t) => {
    document.getElementById(`tab-${t}`).classList.toggle('hidden', t !== tabName);
  });
  document.querySelectorAll('.tab-btn').forEach((btn) => {
    const active = btn.dataset.tab === tabName;
    btn.setAttribute('aria-selected', active ? 'true' : 'false');
    const isHidden = btn.classList.contains('hidden');
    btn.className = `tab-btn px-4 py-2 rounded-lg text-sm font-medium ${active ? 'ava-btn-primary' : 'ava-surface'}${isHidden ? ' hidden' : ''}`;
  });
}

document.querySelectorAll('.tab-btn').forEach((btn) => {
  btn.addEventListener('click', () => showTab(btn.dataset.tab));
});

// --- Cursos & Sala de Aula ---
async function loadCourses() {
  state.courses = await api('/api/courses');
  state.enrollments = await api('/api/enrollments/my');
  const grid = document.getElementById('coursesGrid');

  const isAdmin = state.user && state.user.role === 'Admin';
  const isInstructor = state.user && state.user.role === 'Instructor';

  grid.innerHTML = state.courses.map((c) => {
    const enr = state.enrollments.find((e) => e.courseId === c.id);
    const canManage = isAdmin || (isInstructor && c.instructorId === state.user.id);
    const draftBadge = !c.isPublished
      ? '<span class="text-[11px] px-2 py-0.5 rounded-full border border-amber-500 text-amber-600 font-semibold">Rascunho</span>'
      : '';

    return `
      <article class="ava-surface rounded-2xl p-5 flex flex-col justify-between gap-4 shadow-sm">
        <div>
          <div class="flex items-center justify-between gap-2">
            <div class="flex items-center gap-1.5">
              <span class="ava-badge text-xs px-2.5 py-0.5 rounded-full">${escapeHtml(c.category)}</span>
              ${draftBadge}
            </div>
            <span class="text-xs ava-text-secondary">${Number(c.workloadHours)}h • ${Number(c.lessonsCount)} aulas • ${Number(c.quizzesCount)} quiz</span>
          </div>
          <h3 class="text-lg font-bold mt-2">${escapeHtml(c.title)}</h3>
          <p class="text-sm ava-text-secondary mt-1">${escapeHtml(c.description)}</p>
        </div>
        <div class="flex flex-wrap items-center justify-between gap-2 pt-2 border-t" style="border-color: var(--border-color)">
          <span class="text-xs font-semibold">${enr ? `Progresso: ${Number(enr.progressPercent)}%` : 'Não matriculado'}</span>
          <div class="flex items-center gap-2">
            ${canManage ? `
              <button type="button" data-action="edit-course" data-course-id="${escapeHtml(c.id)}"
                      class="ava-surface px-2.5 py-1.5 rounded-lg text-xs font-medium">Editar</button>
              <button type="button" data-action="delete-course" data-course-id="${escapeHtml(c.id)}"
                      class="px-2.5 py-1.5 rounded-lg text-xs font-medium border border-red-400 text-red-500">Excluir</button>
            ` : ''}
            <button type="button" data-action="open-course" data-course-id="${escapeHtml(c.id)}"
                    class="ava-btn-primary px-4 py-1.5 rounded-lg text-xs font-semibold">
              ${enr ? 'Continuar Curso' : 'Matricular e Acessar'}
            </button>
          </div>
        </div>
      </article>
    `;
  }).join('');

  populateReportCourseSelector();
}

function populateReportCourseSelector() {
  const select = document.getElementById('reportCourseSelector');
  if (!select) return;
  const isAdmin = state.user && state.user.role === 'Admin';
  const exportableCourses = isAdmin
    ? state.courses
    : state.courses.filter((c) => c.instructorId === (state.user && state.user.id));

  select.innerHTML = exportableCourses.length
    ? exportableCourses.map((c) => `<option value="${escapeHtml(c.id)}">${escapeHtml(c.title)}</option>`).join('')
    : '<option value="">Nenhum curso próprio disponível</option>';
}

document.getElementById('coursesGrid').addEventListener('click', async (e) => {
  const btn = e.target.closest('button[data-action]');
  if (!btn) return;
  const courseId = btn.dataset.courseId;
  const action = btn.dataset.action;

  if (action === 'open-course') {
    await openCourse(courseId);
  } else if (action === 'edit-course') {
    openEditCourseForm(courseId);
  } else if (action === 'delete-course') {
    await deleteCourse(courseId);
  }
});

async function openCourse(courseId) {
  try {
    let enrollment = state.enrollments.find((e) => e.courseId === courseId);
    if (!enrollment) {
      enrollment = await api('/api/enrollments', {
        method: 'POST',
        body: JSON.stringify({ courseId })
      });
      state.enrollments.push(enrollment);
      await loadCourses();
      showToast('Matrícula realizada com sucesso!');
    }

    state.activeEnrollment = enrollment;
    state.activeCourse = await api(`/api/courses/${courseId}`);
    renderCourseDetail();
  } catch (err) {
    showToast(err.message, 'error');
  }
}

function renderCourseDetail() {
  const c = state.activeCourse;
  const e = state.activeEnrollment;
  if (!c || !e) return;

  const panel = document.getElementById('courseDetailPanel');
  panel.classList.remove('hidden');

  const progress = Number(e.progressPercent) || 0;
  document.getElementById('detailCategory').textContent = c.category;
  document.getElementById('detailTitle').textContent = c.title;
  document.getElementById('detailDescription').textContent = c.description;
  document.getElementById('detailProgressText').textContent = `Progresso: ${progress}%`;
  document.getElementById('detailProgressBar').style.width = `${progress}%`;
  document.getElementById('detailProgressBarContainer').setAttribute('aria-valuenow', String(progress));
  document.getElementById('detailCertificate').textContent = e.certificateCode
    ? `Certificado: ${e.certificateCode}`
    : '';

  const isAdmin = state.user && state.user.role === 'Admin';
  const isOwner = state.user && state.user.role === 'Instructor' && c.instructorId === state.user.id;
  const authoringTools = document.getElementById('courseAuthoringTools');
  authoringTools.classList.toggle('hidden', !(isAdmin || isOwner));

  const lessonModuleSelect = document.getElementById('lessonModuleSelect');
  lessonModuleSelect.innerHTML = c.modules.length
    ? c.modules.map((m) => `<option value="${escapeHtml(m.id)}">${escapeHtml(m.title)}</option>`).join('')
    : '<option value="">Crie um módulo primeiro</option>';

  const modulesHtml = c.modules.map((m) => `
    <div class="ava-muted rounded-xl p-3 space-y-2">
      <div class="font-bold text-sm">${escapeHtml(m.title)}</div>
      ${m.lessons.map((l) => {
        const done = (e.completedLessonIds || []).includes(l.id);
        return `
          <button type="button" data-lesson-id="${escapeHtml(l.id)}"
                  class="open-lesson-btn w-full text-left ava-surface rounded-lg px-3 py-2 text-xs flex items-center justify-between hover:opacity-90">
            <span>${escapeHtml(l.title)}</span>
            <span class="${done ? 'text-emerald-600 font-bold' : 'ava-text-secondary'}">${done ? '✓' : `${Number(l.durationMinutes)}m`}</span>
          </button>
        `;
      }).join('')}
    </div>
  `).join('');

  const quizzesHtml = (c.quizzes || []).map((q) => `
    <button type="button" data-quiz-id="${escapeHtml(q.id)}"
            class="open-quiz-btn w-full text-left ava-btn-primary rounded-xl px-4 py-3 text-xs font-semibold">
      Avaliação Interativa: ${escapeHtml(q.title)} (Mín. ${Number(q.passingScore)}%)
    </button>
  `).join('');

  document.getElementById('modulesList').innerHTML = modulesHtml + quizzesHtml;
  document.getElementById('lessonViewer').innerHTML = `
    <p class="text-sm ava-text-secondary">Selecione uma aula ou avaliação ao lado para iniciar seus estudos neste curso.</p>
  `;
}

document.getElementById('modulesList').addEventListener('click', (e) => {
  const lessonBtn = e.target.closest('.open-lesson-btn');
  if (lessonBtn) {
    openLesson(lessonBtn.dataset.lessonId);
    return;
  }
  const quizBtn = e.target.closest('.open-quiz-btn');
  if (quizBtn) {
    openQuiz(quizBtn.dataset.quizId);
  }
});

function renderMarkdown(md) {
  const escaped = escapeHtml(md || '');
  return escaped
    .replace(/^## (.+)$/gm, '<h5 class="text-base font-bold mt-3 mb-1">$1</h5>')
    .replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')
    .replace(/`([^`]+)`/g, '<code class="ava-surface px-1.5 py-0.5 rounded text-xs">$1</code>')
    .replace(/^- (.+)$/gm, '<li class="ml-5 list-disc">$1</li>')
    .replace(/\n\n/g, '<div class="h-2"></div>')
    .replace(/\n/g, '<br/>');
}

function openLesson(lessonId) {
  const lesson = state.activeCourse.modules.flatMap((m) => m.lessons).find((l) => l.id === lessonId);
  if (!lesson) return;
  const done = (state.activeEnrollment.completedLessonIds || []).includes(lessonId);

  document.getElementById('lessonViewer').innerHTML = `
    <div class="flex items-center justify-between gap-2">
      <h4 class="text-lg font-bold">${escapeHtml(lesson.title)}</h4>
      <span class="text-xs ava-text-secondary">${Number(lesson.durationMinutes)} min</span>
    </div>
    <div class="text-sm leading-relaxed space-y-1">${renderMarkdown(lesson.contentMarkdown)}</div>
    <div class="pt-4">
      <button type="button" id="completeLessonActionBtn" data-lesson-id="${escapeHtml(lesson.id)}"
              class="ava-btn-primary px-5 py-2 rounded-lg text-sm font-semibold">
        ${done ? 'Aula Concluída ✓' : 'Marcar Aula como Concluída'}
      </button>
    </div>
  `;

  document.getElementById('completeLessonActionBtn').addEventListener('click', () => completeLesson(lesson.id));
}

async function completeLesson(lessonId) {
  try {
    const res = await api(`/api/enrollments/${state.activeEnrollment.id}/lessons/${lessonId}/complete`, {
      method: 'POST'
    });
    state.activeEnrollment = { ...state.activeEnrollment, ...res };
    const idx = state.enrollments.findIndex((x) => x.id === state.activeEnrollment.id);
    if (idx >= 0) state.enrollments[idx] = state.activeEnrollment;

    (res.pluginExecutions || []).forEach((p) => showToast(`[Plugin ${p.pluginName}] ${p.summary}`));

    await Promise.all([refreshUserHeader(), loadCourses()]);
    if (state.user.role === 'Admin' || state.user.role === 'Instructor') {
      await loadReports();
    }
    renderCourseDetail();
    openLesson(lessonId);
  } catch (err) {
    showToast(err.message, 'error');
  }
}

function openQuiz(quizId) {
  const quiz = state.activeCourse.quizzes.find((q) => q.id === quizId);
  if (!quiz) return;

  document.getElementById('lessonViewer').innerHTML = `
    <h4 class="text-lg font-bold">${escapeHtml(quiz.title)}</h4>
    <p class="text-xs ava-text-secondary">Nota mínima para aprovação: ${Number(quiz.passingScore)}%</p>
    <form id="quizForm" class="space-y-4 mt-3">
      ${quiz.questions.map((q, idx) => `
        <fieldset class="ava-surface rounded-xl p-4 space-y-2">
          <legend class="font-semibold text-sm">${idx + 1}. ${escapeHtml(q.statement)}</legend>
          ${q.options.map((opt, optIdx) => `
            <label class="flex items-center gap-2 text-sm cursor-pointer">
              <input type="radio" name="q_${idx}" value="${optIdx}" required />
              <span>${escapeHtml(opt)}</span>
            </label>
          `).join('')}
        </fieldset>
      `).join('')}
      <button type="submit" class="ava-btn-primary px-5 py-2 rounded-lg text-sm font-semibold">Enviar Respostas</button>
    </form>
  `;

  document.getElementById('quizForm').addEventListener('submit', async (e) => {
    e.preventDefault();
    const answers = quiz.questions.map((_, idx) => {
      const checked = document.querySelector(`input[name="q_${idx}"]:checked`);
      return Number(checked.value);
    });
    try {
      const res = await api(`/api/quizzes/${quiz.id}/attempts`, {
        method: 'POST',
        body: JSON.stringify({ selectedOptionIndices: answers })
      });
      showToast(`Nota: ${res.score}% (${res.correctCount}/${res.totalQuestions}) — ${res.passed ? 'APROVADO!' : 'Tente novamente'}`);
      (res.pluginExecutions || []).forEach((p) => showToast(`[Plugin ${p.pluginName}] ${p.summary}`));
      await refreshUserHeader();
      if (state.user.role === 'Admin' || state.user.role === 'Instructor') {
        await loadReports();
      }
    } catch (err) {
      showToast(err.message, 'error');
    }
  });
}

// --- Autoria Pedagógica (Cursos, Módulos, Aulas e Quizzes) ---
document.getElementById('createCourseForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  try {
    await api('/api/courses', {
      method: 'POST',
      body: JSON.stringify({
        title: document.getElementById('newCourseTitle').value,
        category: document.getElementById('newCourseCategory').value,
        workloadHours: Number(document.getElementById('newCourseHours').value),
        description: document.getElementById('newCourseDesc').value,
        isPublished: true
      })
    });
    e.target.reset();
    showToast('Novo curso publicado com sucesso no catálogo!');
    await Promise.all([loadCourses(), loadReports()]);
  } catch (err) {
    showToast(err.message, 'error');
  }
});

function openEditCourseForm(courseId) {
  const c = state.courses.find((x) => x.id === courseId);
  if (!c) return;
  document.getElementById('editCourseId').value = c.id;
  document.getElementById('editCourseTitle').value = c.title;
  document.getElementById('editCourseCategory').value = c.category;
  document.getElementById('editCourseHours').value = c.workloadHours;
  document.getElementById('editCourseDesc').value = c.description;
  document.getElementById('editCoursePublished').checked = Boolean(c.isPublished);
  document.getElementById('editCoursePanel').classList.remove('hidden');
}

document.getElementById('cancelEditCourseBtn').addEventListener('click', () => {
  document.getElementById('editCoursePanel').classList.add('hidden');
});

document.getElementById('editCourseForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  const courseId = document.getElementById('editCourseId').value;
  try {
    await api(`/api/courses/${courseId}`, {
      method: 'PUT',
      body: JSON.stringify({
        title: document.getElementById('editCourseTitle').value,
        description: document.getElementById('editCourseDesc').value,
        category: document.getElementById('editCourseCategory').value,
        workloadHours: Number(document.getElementById('editCourseHours').value),
        isPublished: document.getElementById('editCoursePublished').checked
      })
    });
    document.getElementById('editCoursePanel').classList.add('hidden');
    showToast('Curso atualizado com sucesso!');
    await Promise.all([loadCourses(), loadReports()]);
    if (state.activeCourse && state.activeCourse.id === courseId) {
      state.activeCourse = await api(`/api/courses/${courseId}`);
      renderCourseDetail();
    }
  } catch (err) {
    showToast(err.message, 'error');
  }
});

async function deleteCourse(courseId) {
  const course = state.courses.find((c) => c.id === courseId);
  if (!course) return;
  if (!confirm(`Deseja realmente excluir o curso "${course.title}"?`)) return;

  try {
    await api(`/api/courses/${courseId}`, { method: 'DELETE' });
    showToast('Curso excluído com sucesso!');
    if (state.activeCourse && state.activeCourse.id === courseId) {
      state.activeCourse = null;
      document.getElementById('courseDetailPanel').classList.add('hidden');
    }
    await Promise.all([loadCourses(), loadReports()]);
  } catch (err) {
    showToast(err.message, 'error');
  }
}

document.getElementById('addModuleForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  if (!state.activeCourse) return;
  try {
    await api(`/api/courses/${state.activeCourse.id}/modules`, {
      method: 'POST',
      body: JSON.stringify({
        title: document.getElementById('newModuleTitle').value,
        orderIndex: Number(document.getElementById('newModuleOrder').value)
      })
    });
    e.target.reset();
    state.activeCourse = await api(`/api/courses/${state.activeCourse.id}`);
    await loadCourses();
    renderCourseDetail();
    showToast('Módulo adicionado com sucesso!');
  } catch (err) {
    showToast(err.message, 'error');
  }
});

document.getElementById('addLessonForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  const moduleId = document.getElementById('lessonModuleSelect').value;
  if (!moduleId || !state.activeCourse) return;
  try {
    await api(`/api/modules/${moduleId}/lessons`, {
      method: 'POST',
      body: JSON.stringify({
        title: document.getElementById('newLessonTitle').value,
        orderIndex: Number(document.getElementById('newLessonOrder').value),
        durationMinutes: Number(document.getElementById('newLessonDuration').value),
        contentMarkdown: document.getElementById('newLessonMarkdown').value
      })
    });
    e.target.reset();
    state.activeCourse = await api(`/api/courses/${state.activeCourse.id}`);
    await loadCourses();
    renderCourseDetail();
    showToast('Aula adicionada com sucesso!');
  } catch (err) {
    showToast(err.message, 'error');
  }
});

document.getElementById('addQuizForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  if (!state.activeCourse) return;
  try {
    await api(`/api/courses/${state.activeCourse.id}/quizzes`, {
      method: 'POST',
      body: JSON.stringify({
        title: document.getElementById('newQuizTitle').value,
        passingScore: 70,
        questions: [
          {
            statement: document.getElementById('newQuizStatement').value,
            options: [
              document.getElementById('newQuizOpt0').value,
              document.getElementById('newQuizOpt1').value
            ],
            correctOptionIndex: 0,
            weight: 1
          }
        ]
      })
    });
    e.target.reset();
    state.activeCourse = await api(`/api/courses/${state.activeCourse.id}`);
    await loadCourses();
    renderCourseDetail();
    showToast('Avaliação publicada no curso!');
  } catch (err) {
    showToast(err.message, 'error');
  }
});

// --- Relatórios, Plugins & LGPD ---
async function loadReports() {
  const data = await api('/api/reports/overview');
  document.getElementById('kpiGrid').innerHTML = [
    { label: 'Alunos Ativos', value: Number(data.activeStudents) },
    { label: 'Total de Cursos', value: Number(data.totalCourses) },
    { label: 'Taxa de Conclusão', value: `${Number(data.completionRatePercent)}%` },
    { label: 'Média nas Avaliações', value: `${Number(data.averageQuizScore)}%` }
  ].map((k) => `
    <div class="ava-surface rounded-2xl p-4 shadow-sm">
      <div class="text-xs ava-text-secondary">${escapeHtml(k.label)}</div>
      <div class="text-2xl font-bold mt-1">${escapeHtml(k.value)}</div>
    </div>
  `).join('');
}

async function loadPlugins() {
  const plugins = await api('/api/plugins');
  document.getElementById('pluginsList').innerHTML = plugins.map((p) => `
    <div class="ava-muted rounded-xl p-3">
      <div class="flex items-center justify-between">
        <span class="font-bold text-sm">${escapeHtml(p.name)}</span>
        <span class="ava-badge text-xs px-2 py-0.5 rounded-full">v${escapeHtml(p.version)}</span>
      </div>
      <p class="text-xs ava-text-secondary mt-1">${escapeHtml(p.description)}</p>
    </div>
  `).join('');
}

document.getElementById('exportCsvBtn').addEventListener('click', async () => {
  const courseId = document.getElementById('reportCourseSelector').value;
  if (!courseId) {
    showToast('Selecione um curso válido para exportar o CSV.', 'error');
    return;
  }
  try {
    const blob = await api(`/api/reports/courses/${courseId}/export-csv`);
    triggerDownload(blob, `relatorio-curso-${courseId}.csv`);
    showToast('Relatório CSV exportado com e-mails mascarados (LGPD)!');
  } catch (err) {
    showToast(err.message, 'error');
  }
});

document.getElementById('backupJsonBtn').addEventListener('click', async () => {
  try {
    const data = await api('/api/admin/backup/export-json');
    const blob = data instanceof Blob
      ? data
      : new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' });
    triggerDownload(blob, 'eduflow-backup.json');
    showToast('Backup lógico JSON baixado e registrado na auditoria!');
    if (state.user && state.user.role === 'Admin') await loadAuditLogs();
  } catch (err) {
    showToast(err.message, 'error');
  }
});

document.getElementById('exportLgpdBtn').addEventListener('click', async () => {
  try {
    const data = await api('/api/lgpd/my-data/export');
    const pre = document.getElementById('lgpdPreview');
    pre.textContent = JSON.stringify(data, null, 2);
    pre.classList.remove('hidden');
    showToast('Dados pessoais exportados conforme Art. 18 da LGPD.');
    if (state.user && state.user.role === 'Admin') await loadAuditLogs();
  } catch (err) {
    showToast(err.message, 'error');
  }
});

document.getElementById('toggleRectifyBtn').addEventListener('click', () => {
  document.getElementById('rectifyLgpdForm').classList.toggle('hidden');
});

document.getElementById('rectifyLgpdForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  try {
    await api('/api/lgpd/my-data', {
      method: 'PUT',
      body: JSON.stringify({
        fullName: document.getElementById('rectifyFullName').value,
        email: document.getElementById('rectifyEmail').value
      })
    });
    document.getElementById('rectifyLgpdForm').classList.add('hidden');
    await refreshUserHeader();
    showToast('Dados cadastrais retificados com sucesso (Art. 18, III LGPD)!');
    if (state.user && state.user.role === 'Admin') await loadAuditLogs();
  } catch (err) {
    showToast(err.message, 'error');
  }
});

document.getElementById('anonymizeAccountBtn').addEventListener('click', async () => {
  const confirmed = confirm(
    'ATENÇÃO (Direito ao Esquecimento — Art. 18, VI LGPD):\n\nEsta ação anonimizará permanentemente seu nome e e-mail e encerrará o acesso à conta. Deseja prosseguir?'
  );
  if (!confirmed) return;

  try {
    await api('/api/lgpd/my-data/anonymize', { method: 'POST' });
    showToast('Sua conta foi anonimizada permanentemente conforme a LGPD.');
    performLogout();
  } catch (err) {
    showToast(err.message, 'error');
  }
});

async function loadAuditLogs() {
  try {
    const logs = await api('/api/lgpd/audit-logs');
    const tbody = document.getElementById('auditLogsBody');
    tbody.innerHTML = logs.map((l) => `
      <tr>
        <td class="p-2 whitespace-nowrap">${escapeHtml(new Date(l.occurredAt).toLocaleString('pt-BR'))}</td>
        <td class="p-2 font-semibold">${escapeHtml(l.action)}</td>
        <td class="p-2">${escapeHtml(l.entityName)}</td>
        <td class="p-2 font-mono text-[11px] ava-text-secondary">${escapeHtml(l.maskedPayload)}</td>
      </tr>
    `).join('');
  } catch (err) {
    showToast(err.message, 'error');
  }
}

document.getElementById('refreshAuditLogsBtn').addEventListener('click', loadAuditLogs);

function triggerDownload(blob, filename) {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  a.click();
  URL.revokeObjectURL(url);
}

initApp();
