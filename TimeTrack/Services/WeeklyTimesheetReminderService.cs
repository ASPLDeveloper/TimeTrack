using System.Net;
using System.Net.Mail;
using Microsoft.AspNetCore.Identity;
using TimeTrack.Web.Models;

namespace TimeTrack.Web.Services;

public sealed class WeeklyTimesheetReminderService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<WeeklyTimesheetReminderService> _logger;

    public WeeklyTimesheetReminderService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<WeeklyTimesheetReminderService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!TryGetSchedule(out var enabled, out var reminderDay, out var reminderTime))
        {
            return;
        }

        if (!enabled)
        {
            _logger.LogInformation("Weekly timesheet reminders are disabled by configuration.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTime.Now;
            var daysUntilReminder = ((int)reminderDay - (int)now.DayOfWeek + 7) % 7;
            var nextRun = now.Date.AddDays(daysUntilReminder).Add(reminderTime);
            if (nextRun <= now)
            {
                nextRun = nextRun.AddDays(7);
            }

            try
            {
                await Task.Delay(nextRun - now, stoppingToken);
                await SendRemindersAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "The scheduled weekly timesheet reminder run failed.");
            }
        }
    }

    private bool TryGetSchedule(out bool enabled, out DayOfWeek reminderDay, out TimeSpan reminderTime)
    {
        enabled = !bool.TryParse(_configuration["WeeklyTimesheetReminder:Enabled"], out var configuredEnabled) || configuredEnabled;
        reminderDay = DayOfWeek.Friday;
        reminderTime = new TimeSpan(11, 30, 0);

        var dayValue = _configuration["WeeklyTimesheetReminder:DayOfWeek"];
        if (!string.IsNullOrWhiteSpace(dayValue)
            && (!Enum.TryParse(dayValue, ignoreCase: true, out reminderDay)
                || !Enum.IsDefined(reminderDay)))
        {
            _logger.LogError("Weekly timesheet reminders are disabled because WeeklyTimesheetReminder:DayOfWeek '{DayValue}' is invalid.", dayValue);
            return false;
        }

        var timeValue = _configuration["WeeklyTimesheetReminder:TimeOfDay"];
        if (!string.IsNullOrWhiteSpace(timeValue)
            && (!TimeSpan.TryParse(timeValue, out reminderTime) || reminderTime < TimeSpan.Zero || reminderTime >= TimeSpan.FromDays(1)))
        {
            _logger.LogError("Weekly timesheet reminders are disabled because WeeklyTimesheetReminder:TimeOfDay '{TimeValue}' is invalid. Use a 24-hour HH:mm value.", timeValue);
            return false;
        }

        return true;
    }

    private async Task SendRemindersAsync(CancellationToken cancellationToken)
    {
        var host = _configuration["Email:SmtpHost"];
        var fromAddressValue = _configuration["Email:FromAddress"];
        var fromName = _configuration["Email:FromName"] ?? "TimeTrack";
        var username = _configuration["Email:SmtpUsername"];
        var password = _configuration["Email:SmtpPassword"];
        var port = int.TryParse(_configuration["Email:SmtpPort"], out var configuredPort) ? configuredPort : 587;
        var enableSsl = !bool.TryParse(_configuration["Email:EnableSsl"], out var configuredEnableSsl) || configuredEnableSsl;

        if (string.IsNullOrWhiteSpace(host)
            || string.IsNullOrWhiteSpace(username)
            || string.IsNullOrWhiteSpace(password)
            || port is < 1 or > 65535
            || !MailAddress.TryCreate(fromAddressValue, out var senderAddress))
        {
            _logger.LogError("Weekly timesheet reminders are not sent because Email:SmtpHost, Email:SmtpUsername, Email:SmtpPassword, Email:FromAddress, or a valid Email:SmtpPort is missing or invalid.");
            return;
        }

        using var scope = _scopeFactory.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var timeEntryUsers = new List<ApplicationUser>();
        foreach (var role in Roles.TimesheetUserRoles)
        {
            timeEntryUsers.AddRange(await userManager.GetUsersInRoleAsync(role));
        }

        var recipients = timeEntryUsers
            .DistinctBy(user => user.Id)
            .Where(user => user.IsActive && user.EmailConfirmed && !string.IsNullOrWhiteSpace(user.Email))
            .ToList();

        foreach (var employee in recipients)
        {
            if (!MailAddress.TryCreate(employee.Email, out var recipientAddress))
            {
                _logger.LogWarning("Skipping the weekly reminder for employee {UserId} because the email address is invalid.", employee.Id);
                continue;
            }

            using var message = new MailMessage
            {
                From = new MailAddress(senderAddress.Address, fromName),
                Subject = "Reminder: submit your weekly timesheet",
                Body = $"Hello {employee.FullName},\r\n\r\nPlease complete and submit your weekly timesheet in TimeTrack.\r\n\r\nThank you,\r\nTimeTrack",
                IsBodyHtml = false
            };
            message.To.Add(recipientAddress);

            using var client = new SmtpClient(host, port)
            {
                EnableSsl = enableSsl,
                UseDefaultCredentials = false
            };
            client.Credentials = new NetworkCredential(username, password);

            try
            {
                await client.SendMailAsync(message, cancellationToken);
                _logger.LogInformation("Sent weekly timesheet reminder from {SenderAddress} to employee {UserId}.", senderAddress.Address, employee.Id);
            }
            catch (SmtpException exception)
            {
                _logger.LogError(exception, "Could not send the weekly timesheet reminder to employee {UserId}.", employee.Id);
            }
        }

        _logger.LogInformation("Weekly timesheet reminder run completed for {RecipientCount} eligible employee(s).", recipients.Count);
    }
}
