namespace TimeTrack.Web.Services;

public readonly record struct OperationResult(bool Succeeded, string Message)
{
    public static OperationResult Ok(string message) => new(true, message);
    public static OperationResult Fail(string message) => new(false, message);
}
