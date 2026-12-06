using OpenHolidayIsland.App;
using OpenHolidayIsland.Core.Platform;

if (args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine(StartOptions.Usage);
    return 0;
}

if (Updater.IsUpdateRun(args))
{
    return Updater.Run(args);
}

return SdlHost.Run(StartOptions.Parse(args));
