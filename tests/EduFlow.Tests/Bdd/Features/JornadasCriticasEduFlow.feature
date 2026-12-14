# language: pt
Funcionalidade: Jornada completa de certificação EaD e exercício dos direitos do titular (LGPD Art. 18)

  Cenário: Aluna conclui 100% das aulas e avaliação com excelência recebendo certificado digital e medalhas
    Dado que existe um curso publicado com 2 aulas obrigatórias e 1 avaliação no portal EduFlow AVA
    E que a aluna "Mariana Costa" cria sua conta no portal com 0 pontos
    Quando a aluna realiza matrícula no curso e conclui todas as aulas sequencialmente
    E submete a avaliação final acertando 100% das questões
    Então sua matrícula deve estar com status "Completed", progresso 100% e certificado digital "EDF-"
    E seu perfil deve acumular 170 pontos com as medalhas "Concluinte EaD" e "Quiz Master"

  Cenário: Titular exerce retificação cadastral, portabilidade, anonimização com revogação imediata de JWT e proteção contra lockout do último Admin
    Dado que o aluno "Rafael Souza" está matriculado e autenticado no portal EduFlow AVA
    Quando retifica seu nome cadastral e solicita a portabilidade dos seus dados pessoais (Art. 18 II, III e V)
    Então o pacote exportado reflete os dados atualizados, base legal, contato do DPO e trilha auditada
    Quando solicita a anonimização definitiva da sua conta (Art. 18 VI)
    Então o token JWT anterior é revogado imediatamente retornando 401 em qualquer rota autenticada
    E o único Administrador ativo da plataforma é impedido de se auto-anonimizar com status 409 Conflict
