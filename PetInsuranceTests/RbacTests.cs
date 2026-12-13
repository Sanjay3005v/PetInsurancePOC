using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Moq;
using NUnit.Framework;
using PetInsurance.Controllers;
using PetInsurance.Exceptions;
using PetInsurance.Models;
using PetInsurance.Repositories.Interfaces;
using PetInsurance.Services;
using PetInsurance.Services.Interfaces;

namespace PetInsuranceTests;

[TestFixture]
public class RbacTests
{
    [Test]
    public async Task AuthService_UpdateUserRoleAsync_ValidRole_UpdatesAndSaves()
    {
        var user = new AppUser { UserName = "alice", Role = UserRoles.User };
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetUserByUserNameAsync("alice")).ReturnsAsync(user);
        userRepo.Setup(r => r.SaveUserChangesAsync()).Returns(Task.CompletedTask);

        var authService = new AuthService(userRepo.Object, Mock.Of<IJwtService>());

        await authService.UpdateUserRoleAsync("alice", "admin");

        user.Role.Should().Be(UserRoles.Admin);
        userRepo.Verify(r => r.SaveUserChangesAsync(), Times.Once);
    }

    [Test]
    public async Task AuthService_UpdateUserRoleAsync_InvalidRole_ThrowsBusinessRuleException()
    {
        var authService = new AuthService(Mock.Of<IUserRepository>(), Mock.Of<IJwtService>());

        Func<Task> act = () => authService.UpdateUserRoleAsync("alice", "SuperUser");

        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    [Test]
    public void AuditController_RequiresAdminRole()
    {
        var attr = Attribute.GetCustomAttribute(typeof(AuditController), typeof(AuthorizeAttribute)) as AuthorizeAttribute;

        attr.Should().NotBeNull();
        attr!.Roles.Should().Be(UserRoles.Admin);
    }

    [Test]
    public void BatchController_RequiresAdminOrAgentRole()
    {
        var attr = Attribute.GetCustomAttribute(typeof(BatchController), typeof(AuthorizeAttribute)) as AuthorizeAttribute;

        attr.Should().NotBeNull();
        attr!.Roles.Should().Be($"{UserRoles.Admin},{UserRoles.Agent}");
    }
}
