// The diffra-guardrails CLI.
using Diffra.Guardrails.Tool;

if (args.Length > 0 && args[0] == "deps")
{
    return DepsCommand.Run(args[1..], Console.Out, Console.Error);
}

if (args.Length > 0 && args[0] == "check")
{
    return CheckCommand.Run(args[1..], Console.Out, Console.Error);
}

Console.Error.WriteLine(CheckCommand.Usage);
Console.Error.WriteLine(DepsCommand.Usage);
return 2;
