namespace TimeTrack.Web.Models;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Employee = "Employee";
    public const string Intern = "Intern";
    public const string HR = "HR";
    public const string FunctionConsultant = "Function Consultant";
    public const string TechnicalConsultant = "Technical Consultant";
    public const string SeniorEngineer = "Senior Engineer";

    public const string TimesheetUsers = Employee + "," + Intern + "," + HR + "," + FunctionConsultant + "," + TechnicalConsultant + "," + SeniorEngineer;

    public static readonly string[] TimesheetUserRoles = { Employee, Intern, HR, FunctionConsultant, TechnicalConsultant, SeniorEngineer };
    public static readonly string[] All = { Admin, Manager, Employee, Intern, HR, FunctionConsultant, TechnicalConsultant, SeniorEngineer };
}
