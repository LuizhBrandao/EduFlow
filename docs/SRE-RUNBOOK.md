# Engenharia de Confiabilidade (SRE), Observabilidade e Runbook Operacional — EduFlow AVA

Guia de operação em produção, métricas de confiabilidade (`SLI -> SLO -> SLA`), **Error Budget** e resposta a incidentes.

---

## 1. Governança SRE: SLIs, SLOs, Error Budget e Apdex

| Indicador (SLI) | Meta Interna (SLO — 30 dias) | Acordo Externo (SLA) | Orçamento de Erro (Error Budget) |
| :--- | :--- | :--- | :--- |
| **Disponibilidade HTTP** (`1 - 5xx / Total`) | **99.90%** | 99.50% | **0.10%** (~43m 12s / mês) |
| **Latência Catálogo & Sala de Aula (`p95`)** | **`< 200 ms`** (`p99 < 350 ms`) | `< 500 ms` | Queima monitorada em janelas de 5m e 1h |
| **Latência Submissão Quiz / Certificado (`p95`)** | **`< 350 ms`** (`p99 < 600 ms`) | `< 1000 ms` | Inclui despacho atômico dos `IAvaPlugin` |
| **Apdex (`T = 0.25s`, `4T = 1.0s`)** | **`0.90 – 0.96`** | $\ge 0.85$ | Qualquer `5xx` contabiliza como requisição frustrada |

> **Política de Error Budget:** Caso o consumo do Error Budget mensal ultrapasse `100%`, novas features entram em *freeze* priorizando exclusivamente correções de estabilidade, performance e resiliência.

---

## 2. Arquitetura de Probes e Observabilidade

- **Liveness Probe (`GET /health/live`):** Verifica apenas a vivacidade do processo ASP.NET Core (`Predicate = _ => false`). Evita *CrashLoopBackOff* em cascata no Kubernetes durante manutenções transitórias do banco.
- **Readiness Probe (`GET /health/ready` e `GET /health`):** Executa `DbContextReadinessHealthCheck` (`CanConnectAsync()` no PostgreSQL). Caso o banco fique indisponível, retorna `503 ServiceUnavailable` removendo o Pod do balanceamento do `Service` até a reconexão automática (`EnableRetryOnFailure`).
- **Rastreamento Ponta a Ponta (`X-Correlation-ID`):** Todas as respostas ecoam o cabeçalho `X-Correlation-ID` (e o incluem em `ProblemDetails.extensions.correlationId` e nos logs estruturados JSON em `Production`).

---

## 3. Catálogo Padronizado de Alertas

Padrão semântico: `<Cloud>-<Recurso>-<Ambiente>-<Região>-<Causa>-<Severidade>`

1. **`K8S-EduFlowApi-Prod-BR-Http5xxBurnRate-Critical`**
   - **Condição:** Taxa de respostas `5xx > 1%` por 5 minutos consecutivos.
   - **Roteamento:** PagerDuty / On-Call SRE.
2. **`K8S-EduFlowApi-Prod-BR-ReadinessDatabaseFail-Critical`**
   - **Condição:** `/health/ready` retornando `503` em $\ge 50\%$ das réplicas por 2 minutos.
   - **Roteamento:** PagerDuty / DBA + SRE.
3. **`K8S-EduFlowApi-Prod-BR-LatencyP95Degraded-Warning`**
   - **Condição:** Latência `p95 > 350ms` por 10 minutos.
   - **Roteamento:** Slack / Microsoft Teams `#sre-eduflow-alertas`.

---

## 4. Runbook de Diagnóstico, Mitigação, Backup e Rollback

### 4.1. Diagnóstico Rápido em Kubernetes
```bash
# 1. Verificar saúde dos Pods, eventos e HPA
kubectl get pods,svc,hpa -l app=eduflow-api
kubectl describe deployment eduflow-api

# 2. Inspecionar logs JSON filtrando por CorrelationId reportado pelo usuário
kubectl logs -l app=eduflow-api --tail=200 | grep "CORRELATION_ID_AQUI"
```

### 4.2. Rollback Imediato de Release
```bash
kubectl rollout undo deployment/eduflow-api
kubectl rollout status deployment/eduflow-api --timeout=120s
```

### 4.3. Backup Lógico Seguro (Admin) e Extração Anonimizada para Homologação
- **Backup Administrativo Auditado:** `GET /api/admin/backup/export-json` (requer JWT `Admin`, nunca exporta `PasswordHash` nem `SecurityStamp` e grava `ADMIN_BACKUP_EXPORT` em `AuditLogs`).
- **Snapshot Anonimizado para QA/Dev (LGPD Compliance):** `GET /api/admin/backup/export-json?anonymizePii=true` (mascara todos os nomes e e-mails na origem).

### 4.4. Execução do Teste de Carga (`k6`)
```bash
k6 run -e BASE_URL=http://localhost:8080 tests/load/eduflow-ava-load.k6.js
```
