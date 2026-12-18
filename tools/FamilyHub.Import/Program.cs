using FamilyHub.Import;

if (args.Length > 0 && args[0] == "--legacy-family-ownership")
{
    Environment.ExitCode = await LegacyFamilyOwnershipCommand.RunAsync(args.Skip(1).ToArray());
    return;
}

Environment.ExitCode = await FamilyMealImportCommand.RunAsync(args);
