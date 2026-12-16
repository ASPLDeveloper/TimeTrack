namespace TimeTrack.Web.Models;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Intern = "Intern";
    public const string HR = "HR";
    public const string AdminOrHr = Admin + "," + HR;
    public const string AssociateTechnicalConsultant = "Associate Technical Consultant";
    public const string AssociateFunctionalConsultant = "Associate Functional Consultant";
    public const string PowerBiDeveloper = "Power BI Developer";
    public const string CRMDeveloper = "CRM Developer";
    public const string PowerAppDeveloper = "Power App Developer";
    public const string TechnicalConsultant = "Technical Consultant";
    public const string FunctionConsultant = "Senior Functional Consultant";
    public const string SeniorTechnicalConsultant = "Senior Technical Consultant";
    public const string SeniorEngineer = "Senior Engineer";
    public const string ProjectManager = "Project Manager";
    public const string SCMHead = "SCM Head";

    // Keep existing accounts authorized, but do not offer these legacy roles for new assignments.
    public const string Employee = "Employee";
    public const string LegacyFunctionConsultant = "Function Consultant";

    public const string TimesheetUsers = Employee + "," + AssociateTechnicalConsultant + "," + Intern + "," + HR + "," + LegacyFunctionConsultant + "," + FunctionConsultant + "," + TechnicalConsultant + "," + SeniorEngineer + "," + PowerBiDeveloper + "," + AssociateFunctionalConsultant + "," + SeniorTechnicalConsultant + "," + ProjectManager + "," + CRMDeveloper + "," + PowerAppDeveloper + "," + SCMHead;

    public static readonly string[] TimesheetUserRoles = { Employee, AssociateTechnicalConsultant, Intern, HR, LegacyFunctionConsultant, FunctionConsultant, TechnicalConsultant, SeniorEngineer, PowerBiDeveloper, AssociateFunctionalConsultant, SeniorTechnicalConsultant, ProjectManager, CRMDeveloper, PowerAppDeveloper, SCMHead };
    public static readonly string[] All = { Admin, Manager, AssociateTechnicalConsultant, Intern, HR, FunctionConsultant, TechnicalConsultant, SeniorEngineer, PowerBiDeveloper, AssociateFunctionalConsultant, SeniorTechnicalConsultant, ProjectManager, CRMDeveloper, PowerAppDeveloper, SCMHead };
}
