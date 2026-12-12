const state = {
  token: localStorage.getItem('eduflow_token') || null,
  user: JSON.parse(localStorage.getItem('eduflow_user') || 'null'),
  courses: [],
  enrollments: [],
  activeCourse: null,
  activeEnrollment: null
};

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

// --- Helpers de API e UI ---
async function api(url, options = {}) {
  const headers = { 'Content-Type': 'application/json', ...(options.headers || {}) };
  if (state.token) headers['Authorization'] = `Bearer ${state.token}`;
  const res = await fetch(url, { ...options, headers });
  if (!res.ok) {
    const err = await res.json().catch(() => ({ error: `Erro HTTP ${res.status}` }));
    throw new Error(err.error || `Erro ${res.status}`);
  }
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

// --- Autenticação ---
document.getElementById('loginForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  await performLogin(
    document.getElementById('loginEmail').value,
    document.getElementById('loginPassword').value
  );
});

window.quickLogin = async (email, password) => {
  document.getElementById('loginEmail').value = email;
  document.getElementById('loginPassword').value = password;
  await performLogin(email, password);
};

async function performLogin(email, password) {
  try {
    const data = await api('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password })
    });
    state.token = data.token;
    state.user = data;
    localStorage.setItem('eduflow_token', data.token);
    localStorage.setItem('eduflow_user', JSON.stringify(data));
    showToast(`Bem-vindo(a), ${data.fullName}!`);
    await initApp();
  } catch (err) {
    showToast(err.message, 'error');
  }
}

document.getElementById('logoutBtn').addEventListener('click', () => {
  localStorage.removeItem('eduflow_token');
  localStorage.removeItem('eduflow_user');
  state.token = null;
  state.user = null;
  document.getElementById('authSection').classList.remove('hidden');
  document.getElementById('appSection').classList.add('hidden');
  document.getElementById('userHeaderInfo').classList.add('hidden');
});

// --- Inicialização ---
async function initApp() {
  if (!state.token) return;
  try {
    const me = await api('/api/auth/me');
    state.user = { ...state.user, ...me };
    document.getElementById('authSection').classList.add('hidden');
    document.getElementById('appSection').classList.remove('hidden');
    const headerInfo = document.getElementById('userHeaderInfo');
    headerInfo.classList.remove('hidden');
    headerInfo.classList.add('flex');

    document.getElementById('userBadgeRole').textContent = `${me.fullName} (${me.role})`;
    document.getElementById('userPointsBadge').textContent = `${me.points} pts`;

    const isPrivileged = me.role === 'Admin' || me.role === 'Instructor';
    document.getElementById('tabReportsBtn').classList.toggle('hidden', !isPrivileged);
    document.getElementById('instructorCoursePanel').classList.toggle('hidden', !isPrivileged);
    document.getElementById('backupJsonBtn').classList.toggle('hidden', me.role !== 'Admin');
    document.getElementById('adminAuditPanel').classList.toggle('hidden', me.role !== 'Admin');

    await Promise.all([loadCourses(), loadPlugins()]);
    if (isPrivileged) await loadReports();
    if (me.role === 'Admin') await loadAuditLogs();
  } catch {
    document.getElementById('logoutBtn').click();
  }
}

window.showTab = (tabName) => {
  ['courses', 'reports', 'plugins'].forEach((t) => {
    document.getElementById(`tab-${t}`).classList.toggle('hidden', t !== tabName);
  });
  document.querySelectorAll('.tab-btn').forEach((btn) => {
    const active = btn.dataset.tab === tabName;
    btn.className = `tab-btn px-4 py-2 rounded-lg text-sm font-medium ${active ? 'ava-btn-primary' : 'ava-surface'}`;
  });
};

// --- Cursos & Sala de Aula ---
async function loadCourses() {
  state.courses = await api('/api/courses');
  state.enrollments = await api('/api/enrollments/my');
  const grid = document.getElementById('coursesGrid');

  const isPrivileged = state.user && (state.user.role === 'Admin' || state.user.role === 'Instructor');

  grid.innerHTML = state.courses.map((c) => {
    const enr = state.enrollments.find((e) => e.courseId === c.id);
    return `
      <article class="ava-surface rounded-2xl p-5 flex flex-col justify-between gap-4 shadow-sm">
        <div>
          <div class="flex items-center justify-between gap-2">
            <span class="ava-badge text-xs px-2.5 py-0.5 rounded-full">${c.category}</span>
            <span class="text-xs ava-text-secondary">${c.workloadHours}h • ${c.lessonsCount} aulas • ${c.quizzesCount} quiz</span>
          </div>
          <h3 class="text-lg font-bold mt-2">${c.title}</h3>
          <p class="text-sm ava-text-secondary mt-1">${c.description}</p>
        </div>
        <div class="flex flex-wrap items-center justify-between gap-2 pt-2 border-t" style="border-color: var(--border-color)">
          <span class="text-xs font-semibold">${enr ? `Progresso: ${enr.progressPercent}%` : 'Não matriculado'}</span>
          <div class="flex items-center gap-2">
            ${isPrivileged ? `
              <button onclick="editCourse('${c.id}')" class="ava-surface px-2.5 py-1.5 rounded-lg text-xs font-medium">Editar</button>
              <button onclick="deleteCourse('${c.id}', '${c.title.replace(/'/g, "\\'")}')" class="px-2.5 py-1.5 rounded-lg text-xs font-medium border border-red-400 text-red-500">Excluir</button>
            ` : ''}
            <button onclick="openCourse('${c.id}')" class="ava-btn-primary px-4 py-1.5 rounded-lg text-xs font-semibold">
              ${enr ? 'Continuar Curso' : 'Matricular e Acessar'}
            </button>
          </div>
        </div>
      </article>
    `;
  }).join('');
}

window.openCourse = async (courseId) => {
  let enrollment = state.enrollments.find((e) => e.courseId === courseId);
  if (!enrollment) {
    enrollment = await api('/api/enrollments', {
      method: 'POST',
      body: JSON.stringify({ courseId })
    });
    state.enrollments.push(enrollment);
    showToast('Matrícula realizada com sucesso!');
  }

  state.activeEnrollment = enrollment;
  state.activeCourse = await api(`/api/courses/${courseId}`);
  renderCourseDetail();
};

function renderCourseDetail() {
  const c = state.activeCourse;
  const e = state.activeEnrollment;
  const panel = document.getElementById('courseDetailPanel');
  panel.classList.remove('hidden');

  document.getElementById('detailCategory').textContent = c.category;
  document.getElementById('detailTitle').textContent = c.title;
  document.getElementById('detailDescription').textContent = c.description;
  document.getElementById('detailProgressText').textContent = `Progresso: ${e.progressPercent}%`;
  document.getElementById('detailProgressBar').style.width = `${e.progressPercent}%`;
  document.getElementById('detailCertificate').textContent = e.certificateCode
    ? `Certificado: ${e.certificateCode}`
    : '';

  const modulesHtml = c.modules.map((m) => `
    <div class="ava-muted rounded-xl p-3 space-y-2">
      <div class="font-bold text-sm">${m.title}</div>
      ${m.lessons.map((l) => {
        const done = (e.completedLessonIds || []).includes(l.id);
        return `
          <button onclick="openLesson('${l.id}')" class="w-full text-left ava-surface rounded-lg px-3 py-2 text-xs flex items-center justify-between hover:opacity-90">
            <span>${l.title}</span>
            <span class="${done ? 'text-emerald-600 font-bold' : 'ava-text-secondary'}">${done ? '✓' : `${l.durationMinutes}m`}</span>
          </button>
        `;
      }).join('')}
    </div>
  `).join('');

  const quizzesHtml = (c.quizzes || []).map((q) => `
    <button onclick="openQuiz('${q.id}')" class="w-full text-left ava-btn-primary rounded-xl px-4 py-3 text-xs font-semibold">
      Avaliação Interativa: ${q.title} (Mín. ${q.passingScore}%)
    </button>
  `).join('');

  document.getElementById('modulesList').innerHTML = modulesHtml + quizzesHtml;
  document.getElementById('lessonViewer').innerHTML = `
    <p class="text-sm ava-text-secondary">Selecione uma aula ou avaliação ao lado para iniciar seus estudos neste curso.</p>
  `;
}

function renderMarkdown(md) {
  const escaped = (md || '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;');
  return escaped
    .replace(/^## (.+)$/gm, '<h5 class="text-base font-bold mt-3 mb-1">$1</h5>')
    .replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')
    .replace(/`([^`]+)`/g, '<code class="ava-surface px-1.5 py-0.5 rounded text-xs">$1</code>')
    .replace(/^- (.+)$/gm, '<li class="ml-5 list-disc">$1</li>')
    .replace(/\n\n/g, '<div class="h-2"></div>')
    .replace(/\n/g, '<br/>');
}

window.openLesson = (lessonId) => {
  const lesson = state.activeCourse.modules.flatMap((m) => m.lessons).find((l) => l.id === lessonId);
  const done = (state.activeEnrollment.completedLessonIds || []).includes(lessonId);

  document.getElementById('lessonViewer').innerHTML = `
    <div class="flex items-center justify-between gap-2">
      <h4 class="text-lg font-bold">${lesson.title}</h4>
      <span class="text-xs ava-text-secondary">${lesson.durationMinutes} min</span>
    </div>
    <div class="text-sm leading-relaxed space-y-1">${renderMarkdown(lesson.contentMarkdown)}</div>
    <div class="pt-4">
      <button onclick="completeLesson('${lesson.id}')" class="ava-btn-primary px-5 py-2 rounded-lg text-sm font-semibold">
        ${done ? 'Aula Concluída ✓' : 'Marcar Aula como Concluída'}
      </button>
    </div>
  `;
};

window.completeLesson = async (lessonId) => {
  try {
    const res = await api(`/api/enrollments/${state.activeEnrollment.id}/lessons/${lessonId}/complete`, {
      method: 'POST'
    });
    state.activeEnrollment = { ...state.activeEnrollment, ...res };
    (res.pluginExecutions || []).forEach((p) => showToast(`[Plugin ${p.pluginName}] ${p.summary}`));
    await initApp();
    renderCourseDetail();
    openLesson(lessonId);
  } catch (err) {
    showToast(err.message, 'error');
  }
};

window.openQuiz = (quizId) => {
  const quiz = state.activeCourse.quizzes.find((q) => q.id === quizId);
  document.getElementById('lessonViewer').innerHTML = `
    <h4 class="text-lg font-bold">${quiz.title}</h4>
    <p class="text-xs ava-text-secondary">Nota mínima para aprovação: ${quiz.passingScore}%</p>
    <form id="quizForm" class="space-y-4 mt-3">
      ${quiz.questions.map((q, idx) => `
        <div class="ava-surface rounded-xl p-4 space-y-2">
          <div class="font-semibold text-sm">${idx + 1}. ${q.statement}</div>
          ${q.options.map((opt, optIdx) => `
            <label class="flex items-center gap-2 text-sm cursor-pointer">
              <input type="radio" name="q_${idx}" value="${optIdx}" required />
              <span>${opt}</span>
            </label>
          `).join('')}
        </div>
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
      await initApp();
    } catch (err) {
      showToast(err.message, 'error');
    }
  });
};

// --- Relatórios, Plugins & LGPD ---
async function loadReports() {
  const data = await api('/api/reports/overview');
  document.getElementById('kpiGrid').innerHTML = [
    { label: 'Alunos Ativos', value: data.activeStudents },
    { label: 'Cursos Publicados', value: data.totalCourses },
    { label: 'Taxa de Conclusão', value: `${data.completionRatePercent}%` },
    { label: 'Média nos Quizzes', value: `${data.averageQuizScore}%` }
  ].map((k) => `
    <div class="ava-surface rounded-2xl p-4 shadow-sm">
      <div class="text-xs ava-text-secondary">${k.label}</div>
      <div class="text-2xl font-bold mt-1">${k.value}</div>
    </div>
  `).join('');
}

async function loadPlugins() {
  const plugins = await api('/api/admin/plugins');
  document.getElementById('pluginsList').innerHTML = plugins.map((p) => `
    <div class="ava-muted rounded-xl p-3">
      <div class="flex items-center justify-between">
        <span class="font-bold text-sm">${p.name}</span>
        <span class="ava-badge text-xs px-2 py-0.5 rounded-full">v${p.version}</span>
      </div>
      <p class="text-xs ava-text-secondary mt-1">${p.description}</p>
    </div>
  `).join('');
}

window.exportFirstCourseCsv = async () => {
  if (!state.courses.length) return;
  const blob = await api(`/api/reports/courses/${state.courses[0].id}/export-csv`);
  triggerDownload(blob, 'relatorio-curso-eduflow.csv');
};

window.downloadBackupJson = async () => {
  const data = await api('/api/admin/backup/export-json');
  const blob = data instanceof Blob
    ? data
    : new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' });
  triggerDownload(blob, 'eduflow-backup.json');
  showToast('Backup lógico JSON baixado com sucesso!');
};

window.exportMyLgpdData = async () => {
  const data = await api('/api/lgpd/my-data/export');
  const pre = document.getElementById('lgpdPreview');
  pre.textContent = JSON.stringify(data, null, 2);
  pre.classList.remove('hidden');
  showToast('Dados pessoais exportados conforme Art. 18 da LGPD.');
};

window.loadAuditLogs = async () => {
  try {
    const logs = await api('/api/lgpd/audit-logs');
    const tbody = document.getElementById('auditLogsBody');
    tbody.innerHTML = logs.map((l) => `
      <tr>
        <td class="p-2 whitespace-nowrap">${new Date(l.occurredAt).toLocaleString('pt-BR')}</td>
        <td class="p-2 font-semibold">${l.action}</td>
        <td class="p-2">${l.entityName}</td>
        <td class="p-2 font-mono text-[11px] ava-text-secondary">${l.maskedPayload}</td>
      </tr>
    `).join('');
  } catch (err) {
    showToast(err.message, 'error');
  }
};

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

function triggerDownload(blob, filename) {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  a.click();
  URL.revokeObjectURL(url);
}

window.editCourse = async (courseId) => {
  const c = state.courses.find((x) => x.id === courseId);
  if (!c) return;
  const newTitle = prompt('Novo título do curso:', c.title);
  if (!newTitle) return;
  const newDesc = prompt('Nova descrição do curso:', c.description) ?? c.description;
  const newHours = Number(prompt('Nova carga horária (h):', c.workloadHours)) || c.workloadHours;

  try {
    await api(`/api/courses/${courseId}`, {
      method: 'PUT',
      body: JSON.stringify({
        title: newTitle,
        description: newDesc,
        category: c.category,
        workloadHours: newHours,
        isPublished: c.isPublished
      })
    });
    showToast('Curso atualizado com sucesso (PUT)!');
    await Promise.all([loadCourses(), loadReports()]);
  } catch (err) {
    showToast(err.message, 'error');
  }
};

window.deleteCourse = async (courseId, title) => {
  if (!confirm(`Deseja realmente excluir o curso "${title}"?`)) return;
  try {
    const res = await fetch(`/api/courses/${courseId}`, {
      method: 'DELETE',
      headers: { Authorization: `Bearer ${state.token}` }
    });
    if (!res.ok) throw new Error(`Erro HTTP ${res.status}`);
    showToast('Curso excluído com sucesso (DELETE)!');
    document.getElementById('courseDetailPanel').classList.add('hidden');
    await Promise.all([loadCourses(), loadReports()]);
  } catch (err) {
    showToast(err.message, 'error');
  }
};

initApp();
