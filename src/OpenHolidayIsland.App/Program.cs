using OpenHolidayIsland.App;
using OpenHolidayIsland.Core.Platform;

if (args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine(StartOptions.Usage);
    return 0;
}

return SdlHost.Run(StartOptions.Parse(args));
