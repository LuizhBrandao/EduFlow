using EduFlow.Application.Interfaces;
using EduFlow.Domain.Entities;
using EduFlow.Domain.Enums;

namespace EduFlow.Infrastructure.Persistence;

public static class DbSeeder
{
    public static async Task SeedAsync(EduFlowDbContext db, IPasswordHasher hasher)
    {
        await db.Database.EnsureCreatedAsync();

        if (db.Users.Any()) return;

        var admin = new User("Administrador SESI EaD", "admin@eduflow.edu.br", hasher.Hash("Sesi@2026"), UserRole.Admin);
        var instructor = new User("Prof. Ana Beatriz", "instrutor@eduflow.edu.br", hasher.Hash("Sesi@2026"), UserRole.Instructor);
        var student = new User("Carlos Eduardo", "aluno@eduflow.edu.br", hasher.Hash("Sesi@2026"), UserRole.Student);
        student.AddPoints(20);
        student.AwardBadge("Primeiro Acesso");

        db.Users.AddRange(admin, instructor, student);

        var course1 = new Course(
            "Desenvolvimento Web Responsivo para EaD",
            "Aprenda a criar interfaces acessíveis, responsivas e temas personalizáveis para Ambientes Virtuais de Aprendizagem.",
            "Front-End & UX",
            instructor.Id,
            workloadHours: 24,
            isPublished: true);

        var mod1 = new Module(course1.Id, "Módulo 1: Fundamentos de UI/UX e Responsividade", 1);
        var l1 = new Lesson(mod1.Id, "Design Responsivo Mobile-First com CSS moderno",
            "## Mobile-First na Educação a Distância\n\nProjetar AVAs responsivos garante que estudantes acessem conteúdos em smartphones, tablets e desktops com a mesma ergonomia.\n\n- Use **CSS Variables** para temas personalizáveis.\n- Garanta contraste adequado (WCAG AA).\n- Estruture grids flexíveis com Flexbox e CSS Grid.",
            1, 15);
        var l2 = new Lesson(mod1.Id, "Acessibilidade e Temas Dinâmicos no AVA",
            "## Temas Personalizáveis\n\nAmbientes educacionais atendem públicos diversos. Permitir alternância entre tema institucional, modo escuro e alto contraste melhora a inclusão e a retenção de aprendizado.",
            2, 20);
        mod1.Lessons.AddRange([l1, l2]);
        course1.Modules.Add(mod1);

        var quiz1 = new Quiz(course1.Id, "Avaliação de UI/UX & Responsividade", 70m);
        quiz1.Questions.Add(new QuizQuestion(
            quiz1.Id,
            "Qual recurso CSS facilita a troca dinâmica de paletas de cores em temas de um AVA?",
            ["CSS Custom Properties (Variables)", "Tabelas HTML", "Tags <font>", "Inline styles fixos"],
            0));
        quiz1.Questions.Add(new QuizQuestion(
            quiz1.Id,
            "Qual é o principal benefício da abordagem Mobile-First em plataformas EaD?",
            ["Bloquear acesso via desktop", "Garantir boa experiência desde telas pequenas até desktops", "Remover imagens do curso", "Aumentar o tamanho do CSS"],
            1));
        course1.Quizzes.Add(quiz1);

        var course2 = new Course(
            "APIs RESTful com C# .NET e Segurança LGPD",
            "Construa integrações seguras entre plataformas educacionais com Clean Architecture, JWT, RBAC e Privacy by Design.",
            "Back-End & Arquitetura",
            instructor.Id,
            workloadHours: 32,
            isPublished: true);

        var mod2 = new Module(course2.Id, "Módulo 1: Arquitetura Limpa e Integrações", 1);
        var l3 = new Lesson(mod2.Id, "Comunicação via APIs REST e Contratos Desacoplados",
            "## Integração entre Plataformas\n\nAPIs bem documentadas com OpenAPI/Swagger permitem integrar o AVA com sistemas acadêmicos, ERPs e plataformas de certificação.",
            1, 25);
        var l4 = new Lesson(mod2.Id, "Segurança da Informação, RBAC e LGPD na Prática",
            "## Privacy by Design\n\n- Controle de acesso baseado em papéis (`Admin`, `Instructor`, `Student`).\n- Mascaramento de dados sensíveis em logs de auditoria.\n- Portabilidade e anonimização de dados pessoais.",
            2, 30);
        mod2.Lessons.AddRange([l3, l4]);
        course2.Modules.Add(mod2);

        var quiz2 = new Quiz(course2.Id, "Avaliação de APIs .NET e LGPD", 70m);
        quiz2.Questions.Add(new QuizQuestion(
            quiz2.Id,
            "O que significa o princípio de Privacy by Design na LGPD?",
            ["Salvar senhas em texto puro", "Incorporar proteção de dados desde a concepção da arquitetura", "Compartilhar logs com e-mails abertos", "Desativar autenticação"],
            1));
        course2.Quizzes.Add(quiz2);

        db.Courses.AddRange(course1, course2);

        var enrollment = new Enrollment(course1.Id, student.Id);
        enrollment.CompleteLesson(l1.Id, course1.TotalLessons);
        db.Enrollments.Add(enrollment);

        db.AuditLogs.Add(new AuditLog(
            admin.Id,
            "SYSTEM_SEED",
            "Database",
            "Initial",
            "{\"message\":\"Ambiente EduFlow AVA inicializado com dados demonstrativos\"}",
            "127.0.0.1"));

        await db.SaveChangesAsync();
    }
}
