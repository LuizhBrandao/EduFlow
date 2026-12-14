# Governança de Privacidade, Segurança OWASP Top 10 e Matriz LGPD (RIPD)

Documento de conformidade com a **Lei Geral de Proteção de Dados Pessoais (Lei nº 13.709/2018)** e **OWASP Top 10**.

---

## 1. Papéis e Canal do Encarregado (Art. 5º e Art. 41 da LGPD)

- **Controlador:** Instituição Mantenedora do Ambiente Virtual de Aprendizagem (EduFlow EaD).
- **Operador:** Infraestrutura de Aplicação e Banco de Dados (`EduFlow.Api` + PostgreSQL).
- **Encarregado pelo Tratamento de Dados Pessoais (DPO):** `dpo@eduflow.edu.br` (exibido na interface do titular e incluído no pacote JSON de portabilidade).

---

## 2. Inventário de Dados Pessoais, Finalidade e Base Legal (Art. 7º LGPD)

| Atributo | Classificação | Finalidade Específica | Base Legal (Art. 7º) | Retenção / Descarte |
| :--- | :--- | :--- | :--- | :--- |
| `FullName` | Dado Pessoal Comum | Identificação acadêmica do aluno/instrutor e emissão de certificado. | **Art. 7º, V** — Execução de contrato educacional. | Enquanto a conta estiver ativa ou até solicitação de anonimização. |
| `Email` | Dado Pessoal Comum | Autenticação única, recuperação e comunicação acadêmica. | **Art. 7º, V** — Execução de contrato educacional. | Substituído por `anon-{hash}@anonymized.eduflow.local` na anonimização. |
| `Points` / `Badges` | Dado Acadêmico / Perfil | Engajamento pedagógico por gamificação sem decisões automatizadas restritivas. | **Art. 7º, IX** — Legítimo interesse pedagógico. | Mantido de forma desidentificada para estatísticas agregadas após anonimização. |
| `IpAddress` (`AuditLog`) | Dado Técnico de Segurança | Rastreabilidade forense, prevenção à fraude e auditoria de segurança. | **Art. 7º, II e IX** — Obrigação legal/regulatória (Marco Civil / Art. 46 LGPD). | Retenção restrita ao painel administrativo com payload mascarado. |

> **Nota sobre Dados Sensíveis (Art. 5º, II):** Aplicando o princípio da **Minimização (Privacy by Design)**, o EduFlow AVA **não coleta** dados pessoais sensíveis (biometria, saúde, origem racial, convicção religiosa ou opinião política).

---

## 3. Atendimento Técnico aos Direitos do Titular (Art. 18 da LGPD)

1. **Confirmação e Portabilidade Estruturada (Art. 18, I, II e V):**
   - Endpoint: `GET /api/lgpd/my-data/export`
   - Entrega JSON completo contendo perfil, data de aceite da política, base legal, contato do DPO, matrículas com nomes dos cursos, certificados e histórico de avaliações, registrando `AuditLog` (`LGPD_DATA_EXPORT`).
2. **Correção de Dados Incompletos, Inexatos ou Desatualizados (Art. 18, III):**
   - Endpoint: `PUT /api/lgpd/my-data`
   - Permite atualizar nome completo, e-mail (validando unicidade) e senha (exigindo senha atual e rotacionando `SecurityStamp`), registrando `AuditLog` (`LGPD_DATA_RECTIFICATION`).
3. **Anonimização / Eliminação e Revogação Imediata de Sessão (Art. 18, VI):**
   - Endpoint: `POST /api/lgpd/my-data/anonymize`
   - Substitui irreversivelmente `FullName`, `Email` e `PasswordHash`, desativa a conta (`IsActive = false`), rotaciona `SecurityStamp` (invalidando tokens JWT ativos imediatamente com `401 Unauthorized`) e protege contra lockout do último Administrador ativo (`409 Conflict`).

---

## 4. Controles de Hardening OWASP Top 10 Implementados

- **A01 (Broken Access Control / BOLA / Anti-Fraude):**
  - Verificação estrita de autoria (`course.InstructorId == userId || isAdmin`) em edição/exclusão de cursos, criação de módulos/aulas/quizzes e exportação CSV.
  - Ocultação de cursos em rascunho (`!IsPublished`) e proteção do conteúdo integral (`ContentMarkdown`, `VideoUrl`, questões de `Quiz`) exclusivamente para alunos matriculados.
  - Validação de pertencimento real de `lessonId` ao curso na conclusão de aulas e bloqueio de *farm* repetido de pontos em avaliações já aprovadas.
- **A02 (Cryptographic Failures):**
  - Hashing de senhas com `PBKDF2-HMAC-SHA256` (`210.000` iterações, salt criptográfico de 128 bits e comparação em tempo constante `FixedTimeEquals`).
  - Zero segredos hardcoded em produção (`JwtOptionsResolver` exige chave $\ge 256$ bits via ambiente/Secret Store em `Production`).
- **A03 (Injection — XSS & CSV Formula Injection):**
  - Sanitização `escapeHtml()` em todas as renderizações DOM do portal web + delegação de eventos sem handlers JS inline interpolados.
  - Neutralização RFC 4180 + prefixação contra fórmulas (`=`, `+`, `-`, `@`) no `CsvReportExporter`.
- **A05 & A07 (Security Headers & Brute-Force Protection):**
  - Headers `Content-Security-Policy`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy` e `Permissions-Policy`.
  - `RateLimiter` nativo por IP em `/api/auth/login` e `/api/auth/register` retornando `429 Too Many Requests` em formato `ProblemDetails` (RFC 7807).
