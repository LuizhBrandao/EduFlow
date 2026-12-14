using EduFlow.Domain.Entities;
using EduFlow.Domain.Enums;
using EduFlow.Domain.Exceptions;
using EduFlow.Domain.ValueObjects;

namespace EduFlow.Tests.Unit.Domain;

public sealed class UserAndValueObjectTests
{
    [Fact(DisplayName = "Dado dados válidos, quando criar User, então normaliza nome e e-mail e inicia ativo com SecurityStamp")]
    public void User_CreateValid_ShouldNormalizeAndSetDefaults()
    {
        // Arrange & Act
        var user = new User("  Maria Clara Silva  ", "  MARIA.SILVA@SESISP.ORG.BR  ", "hash_seguro", UserRole.Instructor);

        // Assert
        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Equal("Maria Clara Silva", user.FullName);
        Assert.Equal("maria.silva@sesisp.org.br", user.Email);
        Assert.Equal(UserRole.Instructor, user.Role);
        Assert.True(user.IsActive);
        Assert.Equal(0, user.Points);
        Assert.Empty(user.Badges);
        Assert.False(string.IsNullOrWhiteSpace(user.SecurityStamp));
        Assert.Null(user.AnonymizedAt);
    }

    [Theory(DisplayName = "Dado campos obrigatórios inválidos, quando instanciar User, então lança DomainException")]
    [InlineData("", "valido@teste.com", "hash")]
    [InlineData("   ", "valido@teste.com", "hash")]
    [InlineData("Nome Valido", "", "hash")]
    [InlineData("Nome Valido", "email-sem-arroba", "hash")]
    [InlineData("Nome Valido", "@sem-local.com", "hash")]
    [InlineData("Nome Valido", "local@semdominio", "hash")]
    [InlineData("Nome Valido", "valido@teste.com", "")]
    public void User_CreateInvalid_ShouldThrowDomainException(string fullName, string email, string passwordHash)
    {
        // Act & Assert
        Assert.Throws<DomainException>(() => new User(fullName, email, passwordHash, UserRole.Student));
    }

    [Fact(DisplayName = "Dado nome acima de 160 caracteres ou EmailAddress acima de 160 caracteres, quando validar, então lança DomainException")]
    public void User_And_EmailAddress_ExceedingMaxLength_ShouldThrowDomainException()
    {
        // Arrange
        var longName = new string('A', 161);
        var longEmail = new string('a', 155) + "@ex.com";

        // Act & Assert
        Assert.Throws<DomainException>(() => new User(longName, "ok@ex.com", "hash", UserRole.Student));
        Assert.Throws<DomainException>(() => new EmailAddress(longEmail));
    }

    [Fact(DisplayName = "Dado conta ativa, quando adicionar pontos e medalhas, então acumula pontos positivos e evita medalhas duplicadas")]
    public void User_AddPointsAndBadges_ShouldAccumulateAndBeIdempotent()
    {
        // Arrange
        var user = new User("Carlos", "carlos@eduflow.edu.br", "hash", UserRole.Student);

        // Act
        user.AddPoints(50);
        user.AddPoints(0);
        user.AddPoints(-20);
        user.AwardBadge("  Quiz Master ");
        user.AwardBadge("Quiz Master");
        user.AwardBadge("   ");

        // Assert
        Assert.Equal(50, user.Points);
        Assert.Single(user.Badges);
        Assert.Equal("Quiz Master", user.Badges[0]);
    }

    [Fact(DisplayName = "Dado titular ativo, quando retificar dados pessoais (Art. 18 III LGPD), então atualiza perfil e rotaciona SecurityStamp se trocar senha")]
    public void User_UpdatePersonalData_ShouldUpdateFieldsAndRotateSecurityStampOnPasswordChange()
    {
        // Arrange
        var user = new User("Nome Antigo", "antigo@eduflow.edu.br", "hash_antigo", UserRole.Student);
        var initialStamp = user.SecurityStamp;

        // Act
        user.UpdatePersonalData("  Nome Corrigido  ", "  NOVO@EDUFLOW.EDU.BR ", null);
        var stampAfterProfileOnly = user.SecurityStamp;

        user.UpdatePersonalData("Nome Corrigido", "novo@eduflow.edu.br", "novo_hash_forte");

        // Assert
        Assert.Equal("Nome Corrigido", user.FullName);
        Assert.Equal("novo@eduflow.edu.br", user.Email);
        Assert.Equal(initialStamp, stampAfterProfileOnly);
        Assert.NotEqual(initialStamp, user.SecurityStamp);
        Assert.Equal("novo_hash_forte", user.PasswordHash);
    }

    [Fact(DisplayName = "Dado titular ativo, quando anonimizar conta (Art. 18 VI LGPD), então remove PII irreversivelmente, rotaciona SecurityStamp e bloqueia mutações")]
    public void User_Anonymize_ShouldScrubPiiBeIdempotentAndBlockFurtherMutations()
    {
        // Arrange
        var user = new User("Maria Silva", "maria@sesisp.org.br", "hash123", UserRole.Student);
        var originalStamp = user.SecurityStamp;

        // Act
        user.Anonymize();
        var firstAnonymizedAt = user.AnonymizedAt;
        user.Anonymize(); // Idempotência na 2ª chamada

        // Assert
        Assert.False(user.IsActive);
        Assert.NotNull(user.AnonymizedAt);
        Assert.Equal(firstAnonymizedAt, user.AnonymizedAt);
        Assert.DoesNotContain("Maria", user.FullName);
        Assert.EndsWith("@anonymized.eduflow.local", user.Email);
        Assert.Equal("ANONYMIZED", user.PasswordHash);
        Assert.NotEqual(originalStamp, user.SecurityStamp);

        Assert.Throws<DomainException>(() => user.AddPoints(10));
        Assert.Throws<DomainException>(() => user.AwardBadge("Nova Badge"));
        Assert.Throws<DomainException>(() => user.UpdatePersonalData("Outro Nome", "outro@teste.com"));
    }
}
