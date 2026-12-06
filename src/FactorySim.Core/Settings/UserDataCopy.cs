using System.Collections.Generic;

namespace FactorySim.Core.Settings;

/// <summary>What <see cref="UserDataMigration.Migrate"/> did: the number of files copied, and what could not be copied.</summary>
public sealed record UserDataCopy(int Copied, IReadOnlyList<string> Failed);
