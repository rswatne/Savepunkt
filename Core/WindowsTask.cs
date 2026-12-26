using System;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Principal;

partial class Savepunkt
{
    // One task per Windows account, because a shared installation has several users.
    const string RunArgument = "--run-schedule";
    static string TaskName() { return "Savepunkt backup " + WindowsIdentity.GetCurrent().User.Value; }
    static string ThisProgram() { return typeof(Savepunkt).Assembly.Location; }

    static string TaskXml(Options o, string program, DateTime now)
    {
        TimeSpan time;
        if (!TimeSpan.TryParseExact(o.Time, @"hh\:mm", null, out time)) throw new IOException("Check the schedule time.");
        string days = o.Frequency == "Weekly"
            ? "<ScheduleByWeek><WeeksInterval>1</WeeksInterval><DaysOfWeek><" + (DayOfWeek)o.Weekday + " /></DaysOfWeek></ScheduleByWeek>"
            : "<ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay>";
        var start = now.Date + time; if (start <= now) start = start.AddDays(1);
        return "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
            "<RegistrationInfo><Description>Runs the Savepunkt backup schedule. Change it in Savepunkt.</Description></RegistrationInfo>" +
            "<Triggers><CalendarTrigger><StartBoundary>" + start.ToString("yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + "</StartBoundary>" + days + "</CalendarTrigger></Triggers>" +
            "<Principals><Principal id=\"Author\"><UserId>" + WindowsIdentity.GetCurrent().User.Value + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>" +
            "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
            "<StartWhenAvailable>" + (o.CatchUp ? "true" : "false") + "</StartWhenAvailable><ExecutionTimeLimit>PT0S</ExecutionTimeLimit></Settings>" +
            "<Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(program) + "</Command><Arguments>" + RunArgument + "</Arguments></Exec></Actions></Task>";
    }
    static dynamic TaskFolder()
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
        service.Connect();
        return service.GetFolder("\\");
    }
    static void RegisterTask(string name, string xml)
    {
        // Create or replace, for the signed-in user only.
        TaskFolder().RegisterTask(name, xml, 6, null, null, 3, null);
    }
    static string TaskDefinition(string name)
    {
        try { return (string)TaskFolder().GetTask(name).Xml; }
        catch (FileNotFoundException) { return null; }
    }
    static string TaskProgram(string name)
    {
        var xml = TaskDefinition(name); if (xml == null) return null;
        return System.Xml.Linq.XDocument.Parse(xml).Descendants().Where(x => x.Name.LocalName == "Command").Select(x => x.Value.Trim('"')).FirstOrDefault() ?? "";
    }
    static void DeleteTask(string name)
    {
        try { TaskFolder().DeleteTask(name, 0); }
        catch (FileNotFoundException) { }
    }
    // Setup calls these through the installed program. A task that starts a
    // different copy is left alone.
    static bool MoveTask(string name, string previous, string program)
    {
        if (!CI.Equals(TaskProgram(name), previous)) return false;
        var xml = System.Xml.Linq.XDocument.Parse(TaskDefinition(name));
        xml.Descendants().First(x => x.Name.LocalName == "Command").Value = program;
        RegisterTask(name, xml.ToString());
        return true;
    }
    static bool RemoveTask(string name, string program)
    {
        if (!CI.Equals(TaskProgram(name), program)) return false;
        DeleteTask(name); return true;
    }
    static bool TaskCommand(string[] args)
    {
        if (args.Length == 0 || (args[0] != "--move-task" && args[0] != "--remove-task")) return false;
        try
        {
            if (args[0] == "--remove-task") RemoveTask(TaskName(), ThisProgram());
            else if (args.Length == 2) MoveTask(TaskName(), args[1], ThisProgram());
            else Environment.ExitCode = 2;
        }
        catch (Exception) { Environment.ExitCode = 1; }
        return true;
    }
    static bool NeedsTask(Options o)
    {
        return !portable && o.ByProfile && o.Background && (o.Frequency == "Daily" || o.Frequency == "Weekly");
    }
    static string TaskProblem()
    {
        if (!NeedsTask(prefs)) return null;
        try
        {
            var program = TaskProgram(TaskName());
            if (program == null) return "The Windows task is missing. Save the schedule again.";
            return File.Exists(program) ? null : "The Windows task starts a program that no longer exists. Save the schedule again.";
        }
        catch (Exception ex) { return "Could not check the Windows task. " + ex.Message; }
    }
}
