# Engenharia Upstream, Linguagem Ubíqua, Context Map e ADRs — EduFlow AVA

Documento vivo de arquitetura seguindo **Domain-Driven Design (DDD Estratégico e Tático)**, **Clean Architecture / Ports & Adapters** e os princípios **SOLID**.

---

## 1. Dicionário da Linguagem Ubíqua

| Termo de Domínio (PT-BR / Código) | Definição Precisa e Invariantes | Contexto Delimitado |
| :--- | :--- | :--- |
| **Conta de Titular (`User`)** | Identidade autenticável na plataforma (`Student`, `Instructor` ou `Admin`), protegida por `EmailAddress` validado, hash PBKDF2-SHA256 (`v2.210000`) e `SecurityStamp` de revogação imediata. | Identidade & Governança LGPD |
| **Curso (`Course`)** | Raiz de Agregado do catálogo pedagógico. Contém `Modules` e `Quizzes`, pertence a um `InstructorId` responsável e pode estar em rascunho (`IsPublished = false`) ou publicado. | Catálogo & Autoria Pedagógica |
| **Módulo (`Module`) & Aula (`Lesson`)** | Unidades didáticas ordenadas (`OrderIndex`) em Markdown e vídeo HTTPS opcional. Só podem ser modificadas por quem detém autoria sobre o `Course` ou `Admin`. | Catálogo & Autoria Pedagógica |
| **Matrícula (`Enrollment`)** | Vínculo formal entre um aluno e um curso publicado (`Active`, `Completed`, `Cancelled`). Calcula progresso exclusivamente sobre o conjunto válido de aulas do curso e habilita certificação somente ao atingir `100%`. | Jornada Acadêmica & Progresso |
| **Avaliação (`Quiz`) & Tentativa (`QuizAttempt`)** | Instrumento avaliativo com questões de múltipla escolha ponderadas (`Weight >= 0.1`) e nota mínima (`PassingScore`). `CorrectOptionIndex` nunca é exposto em DTOs públicos. | Avaliações & Certificação |
| **Plugin do AVA (`IAvaPlugin`)** | Extensão modular acionada por eventos de domínio (`LessonCompleted`, `QuizPassed`, `CourseCompleted`) via `PluginDispatcher` dentro do mesmo `IUnitOfWork` atômico. | Extensibilidade & Engajamento |
| **Registro de Auditoria (`AuditLog`)** | Evidência imutável de operações críticas de segurança e privacidade com payload sanitizado por `SensitiveDataMasker`. | Identidade & Governança LGPD |

---

## 2. Mapa de Contextos (Context Map) & Arquitetura em Camadas

```mermaid
flowchart TD
    UI["Portal Web Responsivo (WCAG AA + 4 Temas) / Clientes REST"] --> API["EduFlow.Api (Controllers, RFC 7807 ProblemDetails, RateLimiter, SecurityHeaders, X-Correlation-ID)"]
    API --> APP["EduFlow.Application (Use Cases, DTOs Validados, PluginDispatcher, Hot Cache IMemoryCache)"]
    APP --> DOM["EduFlow.Domain (Entidades Ricas, Value Objects, Invariantes, IAvaPlugin)"]
    INFRA["EduFlow.Infrastructure (EF Core PostgreSQL, IEntityTypeConfiguration, JWT + SecurityStamp, PBKDF2, CSV/Backup)"] --> APP
    INFRA --> DOM
```

### Event Storming dos Eventos Pivotais do AVA

```mermaid
sequenceDiagram
    participant Aluno
    participant API as EduFlow.Api / UseCases
    participant Dom as Agregado Enrollment / Quiz
    participant Plug as PluginDispatcher (Gamification + Certificate)
    participant DB as IUnitOfWork (PostgreSQL)

    Aluno->>API: POST /api/enrollments/{id}/lessons/{lessonId}/complete
    API->>Dom: Valida pertencimento da aula ao curso + CompleteLesson()
    Dom-->>API: ProgressPercent = 100%, Status = Completed
    API->>Plug: Dispatch(LessonCompleted) + Dispatch(CourseCompleted)
    Plug-->>API: +10 pts, +100 pts, Badge "Concluinte EaD", Certificado "EDF-YYYY-XXXXXX"
    API->>DB: SaveChangesAsync() (Transação Única Atômica)
    API-->>Aluno: 200 OK (CompleteLessonResponseDto)
```

---

## 3. Architecture Decision Records (ADRs)

### ADR-001: Monolito Modular em Clean Architecture com Repositórios Segregados (ISP)
- **Contexto:** Necessidade de isolar regras pedagógicas e de privacidade sem acoplar Controllers ao Entity Framework Core.
- **Decisão:** Adotar 4 camadas estritas (`Domain`, `Application`, `Infrastructure`, `Api`), segregando persistência em interfaces coesas (`IUserRepository`, `ICourseRepository`, `IEnrollmentRepository`, `IQuizRepository`, `IAuditLogRepository`, `IAnalyticsReadGateway` e `IUnitOfWork`).
- **Consequências:** Testabilidade unitária instantânea com `Moq` e zero vazamento de entidades puras na superfície HTTP.

### ADR-002: Extensibilidade de Plugins (`IAvaPlugin`) com Atomicidade Transacional (`IUnitOfWork`)
- **Contexto:** Plugins educacionais (`GamificationPlugin` e `CertificatePlugin`) reagem à conclusão de aulas, avaliações e cursos. Commits isolados por plugin causavam risco de inconsistência parcial.
- **Decisão:** Os plugins mutam o estado das entidades dentro do mesmo escopo transacional e o Caso de Uso executa um único `IUnitOfWork.SaveChangesAsync` ao final.

### ADR-003: Revogação Imediata de Sessão via `SecurityStamp` no `JwtBearerEvents`
- **Contexto:** Tokens JWT puramente stateless continuariam válidos após anonimização LGPD (`IsActive = false`) ou troca de credenciais.
- **Decisão:** Incluir claim `security_stamp` no JWT e validar `user.IsActive`, `user.AnonymizedAt == null` e igualdade do `SecurityStamp` em `OnTokenValidated`, revogando o acesso no exato instante da anonimização.

### ADR-004: Persistência EF Core Otimizada (`IEntityTypeConfiguration`, `.AsNoTracking()`, `.AsSplitQuery()` e Hot Cache)
- **Contexto:** Evitar explosão cartesiana em grafos `Course -> Modules -> Lessons` + `Quizzes -> Questions` e leituras repetidas do catálogo público.
- **Decisão:** Isolar mapeamentos Fluent API com precisão decimal `(5,2)`, usar projeções SQL e `.AsNoTracking().AsSplitQuery()` nas leituras e aplicar `IMemoryCache` (*Cache-Aside*) no catálogo com invalidação imediata nas mutações.
