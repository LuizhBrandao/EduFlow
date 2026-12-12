# EduFlow AVA — Ambiente Virtual de Aprendizagem Modular

Projeto full-stack desenvolvido em **C# (.NET 10)**, **PostgreSQL**, **HTML5, CSS3, JavaScript e Tailwind CSS**, projetado especificamente para demonstrar domínio técnico em **Educação a Distância (EaD)**, **Ambientes Virtuais de Aprendizagem (AVA/LMS)**, **APIs REST**, **Segurança da Informação (RBAC + LGPD)** e **DevOps**.

---

## Alinhamento com a Vaga (Desenvolvedor de Sistemas I — SESI SP)

| Requisito / Atividade da Vaga | Como o EduFlow AVA atende |
| :--- | :--- |
| **HTML, CSS, JavaScript e Design Responsivo** | Frontend responsivo (mobile-first) com Tailwind CSS via CDN e JavaScript modular consumindo a API REST. |
| **Personalização de Temas para AVA** | Motor de temas via CSS Custom Properties (`Padrão`, `Institucional SESI`, `Modo Escuro` e `Alto Contraste` para acessibilidade). |
| **Desenvolvimento e Customização de Plugins** | Arquitetura extensível baseada na interface `IAvaPlugin` (DI), com `GamificationPlugin` (pontos/badges) e `CertificatePlugin` (certificados digitais). |
| **Recursos Educacionais Digitais & Avaliações** | Cursos estruturados em módulos, aulas em Markdown, controle de progresso e quizzes interativos com correção automática. |
| **Usuários, Perfis e Permissões (RBAC)** | Autenticação JWT com perfis `Admin`, `Instructor` e `Student` e políticas de autorização por endpoint. |
| **Segurança da Informação e LGPD** | Hash de senhas com PBKDF2, mascaramento de dados sensíveis em logs de auditoria (`SensitiveDataMasker`), portabilidade (`/api/lgpd/my-data/export`) e anonimização (`/api/lgpd/my-data/anonymize`). |
| **Relatórios e Indicadores** | Dashboard com taxa de conclusão, média de notas e alunos ativos + exportação em **CSV** com e-mails mascarados. |
| **Backup, Monitoramento e DevOps** | Endpoint de backup lógico JSON (`/api/admin/backup/export-json`), Health Check (`/health`), Docker Compose com PostgreSQL 16 e CI no GitHub Actions. |

---

## Arquitetura (Clean Architecture + DDD + SOLID)

```text
EduFlow.sln
├── src/
│   ├── EduFlow.Domain/          # Entidades DDD, Enums e contrato IAvaPlugin (zero dependências externas)
│   ├── EduFlow.Application/     # DTOs, Interfaces, PluginDispatcher, GamificationPlugin e CertificatePlugin
│   ├── EduFlow.Infrastructure/  # EF Core (PostgreSQL), JWT, PBKDF2, LGPD Masker, CSV/JSON Export e Seeder
│   └── EduFlow.Api/             # Controllers REST, Swagger, HealthChecks e Frontend responsivo (wwwroot)
└── tests/
    └── EduFlow.Tests/           # Testes automatizados xUnit (Regras de Domínio, LGPD e Plugins)
```

---

## Como Executar

### Opção 1: Docker Compose (Recomendado — 1 comando com PostgreSQL 16)
```bash
docker compose up --build
```
Acesse:
- **Portal AVA (Frontend):** `http://localhost:8080`
- **Swagger / OpenAPI:** `http://localhost:8080/swagger`
- **Health Check:** `http://localhost:8080/health`

### Opção 2: Rodar testes automatizados localmente
```bash
dotnet test
```

---

## Contas Demonstrativas (Pré-carregadas via Seeder)

| Perfil | E-mail | Senha | O que demonstrar |
| :--- | :--- | :--- | :--- |
| **Aluno** | `aluno@eduflow.edu.br` | `Sesi@2026` | Matricular em cursos, concluir aulas, responder quizzes, ganhar pontos/badges e certificado digital. |
| **Instrutor** | `instrutor@eduflow.edu.br` | `Sesi@2026` | Acessar Dashboard de Indicadores e exportar relatório CSV. |
| **Admin** | `admin@eduflow.edu.br` | `Sesi@2026` | Tudo acima + Backup lógico JSON do banco e logs de auditoria LGPD. |

---

## Roteiro de 5 Minutos para Apresentação na Entrevista

1. **Personalização Visual & Acessibilidade (30s):** No topo do portal, alterne entre os temas *Padrão*, *Institucional (SESI)*, *Modo Escuro* e *Alto Contraste*, destacando o uso de CSS Variables e design responsivo.
2. **Jornada do Aluno & Plugins em Ação (1m30s):** Clique em **Demo Aluno**, abra um curso, conclua as aulas e responda o quiz. Mostre as notificações em tempo real dos plugins `GamificationPlugin` (+pontos/badges) e `CertificatePlugin` (emissão do código do certificado).
3. **Indicadores, Relatórios & Backup (1m):** Troque para **Demo Admin**, abra a aba **Indicadores & Relatórios**, mostre os KPIs, baixe o **CSV** (destacando o e-mail mascarado pela LGPD) e o **Backup JSON**.
4. **Privacidade (LGPD) & Extensibilidade (1m):** Na aba **Plugins & LGPD**, mostre os plugins carregados dinamicamente via DI e clique em **Exportar Meus Dados (JSON)**.
5. **Engenharia & DevOps (1m):** Abra o `/swagger`, o `/health` e mencione a Clean Architecture, os testes xUnit, o `Dockerfile` multi-stage não-root e o pipeline CI do GitHub Actions.
