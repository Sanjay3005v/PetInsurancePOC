using System;

namespace PetInsurance.Models;

public static class UserRoles
{
    public const string Admin = "Admin";
    public const string Agent = "Agent";
    public const string User = "User";

    public static bool IsValid(string? role) =>
        string.Equals(role, Admin, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(role, Agent, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(role, User, StringComparison.OrdinalIgnoreCase);

    public static string Normalize(string role)
    {
        if (string.Equals(role, Admin, StringComparison.OrdinalIgnoreCase)) return Admin;
        if (string.Equals(role, Agent, StringComparison.OrdinalIgnoreCase)) return Agent;
        return User;
    }
}
