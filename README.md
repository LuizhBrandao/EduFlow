# EduFlow AVA — Ambiente Virtual de Aprendizagem Modular (.NET 10)

Plataforma full-stack de **Educação a Distância (EaD)** construída em **C# (.NET 10)**, **PostgreSQL 16**, **Clean Architecture + DDD + SOLID** e **Portal Web Responsivo (WCAG AA + Tailwind CSS)**, projetada com foco em **extensibilidade por Plugins (`IAvaPlugin`)**, **Segurança OWASP Top 10 (RBAC + Anti-BOLA + Rate Limiting + CSP)**, **Conformidade Integral LGPD (Art. 18 & Art. 46)** e **Engenharia DevSecOps/SRE**.

---

## Destaques Técnicos & Alinhamento de Engenharia

| Pilar | Implementação no EduFlow AVA |
| :--- | :--- |
| **Clean Architecture, DDD & SOLID** | 4 camadas isoladas (`Domain`, `Application`, `Infrastructure`, `Api`), entidades ricas com coleções encapsuladas (`IReadOnlyList<T>`), Objeto de Valor `EmailAddress`, Casos de Uso dedicados, repositórios segregados por Agregado (ISP) e `IUnitOfWork` atômico. |
| **Motor de Plugins (`IAvaPlugin`)** | Arquitetura extensível via Injeção de Dependência com `GamificationPlugin` (pontos + badges `"Quiz Master"` e `"Concluinte EaD"`) e `CertificatePlugin` (certificado digital verificável `EDF-YYYY-XXXXXX`), executados em transação única atômica. |
| **Frontend Responsivo & 4 Temas Acessíveis** | Portal mobile-first com atributos ARIA/WCAG 2.1 AA, sanitização estrita Anti-XSS (`escapeHtml`), suporte a `ProblemDetails` (RFC 7807) e 4 temas via CSS Custom Properties (`Padrão`, `Institucional SESI`, `Modo Escuro` e `Alto Contraste`). |
| **Segurança AppSec (OWASP Top 10)** | JWT com revogação imediata por `SecurityStamp`, PBKDF2-SHA256 (`210.000` iterações + `FixedTimeEquals`), proteção BOLA/IDOR horizontal entre instrutores, validação anti-fraude em aulas/quizzes, proteção contra CSV Formula Injection, Rate Limiting em `/api/auth` e Security Headers (`CSP`, `X-Frame-Options: DENY`, `nosniff`). |
| **Privacidade & LGPD (Lei 13.709/2018)** | Portabilidade estruturada (`GET /api/lgpd/my-data/export`), Retificação Cadastral (`PUT /api/lgpd/my-data`), Direito à Anonimização com revogação instantânea de sessão (`POST /api/lgpd/my-data/anonymize`), proteção anti-lockout do último Admin e `SensitiveDataMasker` em logs e relatórios CSV. |
| **Observabilidade, SRE & DevSecOps** | Probes segregadas `/health/live` e `/health/ready` (`DbContextReadinessHealthCheck`), rastreamento `X-Correlation-ID` com escopo estruturado de logs, Swagger + ReDoc (`/redoc`), `Dockerfile` Alpine non-root, `docker-compose.yml` endurecido, manifestos Kubernetes (`k8s/` com HPA) e CI GitHub Actions com gate de cobertura $\ge 85\%$ + scan NuGet + Trivy CVE Scan. |

---

## Estrutura da Solução

```text
EduFlow.slnx
├── src/
│   ├── EduFlow.Domain/          # Entidades DDD ricas, Value Objects, Exceções de Domínio e contrato IAvaPlugin
│   ├── EduFlow.Application/     # Casos de Uso, DTOs validados, Interfaces ISP, Hot Cache e Plugins do AVA
│   ├── EduFlow.Infrastructure/  # EF Core (IEntityTypeConfiguration, AsNoTracking/AsSplitQuery), JWT, PBKDF2, CSV e Backup
│   └── EduFlow.Api/             # Controllers REST, RFC 7807 ProblemDetails, Middlewares, HealthChecks e Portal Web (wwwroot)
├── tests/
│   ├── EduFlow.Tests/           # Pirâmide de Testes: Unitários (xUnit + Moq), Integração (WebApplicationFactory) e BDD (.feature)
│   └── load/                    # Script k6 de Smoke, Load e Spike Test com thresholds de latência p95/p99
├── k8s/                         # Manifestos Kubernetes prontos para EKS/AKS (Deployment, Service, ConfigMap, Secret, HPA, Ingress)
└── docs/                        # Documentação Viva: Arquitetura/DDD/ADRs, Matriz LGPD/RIPD e Runbook SRE
```

### Documentação Viva (3 Níveis)
- **Arquitetura, Linguagem Ubíqua & ADRs:** [`docs/ARCHITECTURE-DDD-ADRS.md`](docs/ARCHITECTURE-DDD-ADRS.md)
- **Segurança OWASP Top 10 & Matriz LGPD / RIPD:** [`docs/SECURITY-LGPD-RIPD.md`](docs/SECURITY-LGPD-RIPD.md)
- **Governança SRE (SLI/SLO/Error Budget) & Runbook Operacional:** [`docs/SRE-RUNBOOK.md`](docs/SRE-RUNBOOK.md)

---

## Como Executar

### Opção 1: Docker Compose (PostgreSQL 16 + API Non-Root com Healthchecks)
```bash
cp .env.example .env
docker compose up --build
```
Acesse:
- **Portal AVA (Frontend):** `http://localhost:8080`
- **Swagger UI (Interativo):** `http://localhost:8080/swagger`
- **ReDoc (Documentação Executiva):** `http://localhost:8080/redoc`
- **Health Checks (Liveness / Readiness):** `http://localhost:8080/health/live` e `http://localhost:8080/health/ready`

### Opção 2: Execução Local & Suíte Completa de Testes (.NET 10 SDK)
```bash
dotnet build --configuration Release -warnaserror
dotnet test --configuration Release --collect:"XPlat Code Coverage"
```

---

## Contas Demonstrativas (Pré-carregadas via Seeder Idempotente)

| Perfil | E-mail | Senha | Capacidades Demonstradas |
| :--- | :--- | :--- | :--- |
| **Aluno** | `aluno@eduflow.edu.br` | `Sesi@2026` | Matrícula em cursos publicados, estudo em Markdown, conclusão de aulas, avaliações interativas, pontos/badges, certificado digital e Central LGPD (portabilidade, retificação e anonimização). |
| **Instrutor** | `instrutor@eduflow.edu.br` | `Sesi@2026` | Publicação e edição dos próprios cursos, autoria de módulos, aulas e avaliações, Dashboard de Indicadores e exportação de relatório CSV com e-mails mascarados. |
| **Admin** | `admin@eduflow.edu.br` | `Sesi@2026` | Governança integral do catálogo, Backup lógico JSON (padrão ou com PII anonimizada para QA/Homologação) e auditoria de logs LGPD em tempo real. |
