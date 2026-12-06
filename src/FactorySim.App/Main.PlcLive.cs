using System;
using FactorySim.App.Ui.Plc;
using FactorySim.Core.Tags;

namespace FactorySim.App;

/// <summary>Plan 66: what the table <em>Live waarden</em> asks of the main window.</summary>
public partial class Main
{
    private sealed partial class PlcHost : IPlcLiveHost
    {
        public void ForceTag(string tag, long value)
        {
            if (_main._tags.Find(tag) is not { } definition)
            {
                return;
            }

            if (definition.Kind == TagKind.Int)
            {
                _main._hud.SetForceNumber(tag, (int)Math.Clamp(value, int.MinValue, int.MaxValue));
            }
            else
            {
                _main._hud.SetForce(tag, value != 0 ? 2 : 1);
            }
        }

        public void ReleaseTag(string tag)
        {
            if (_main._tags.Find(tag) is not null)
            {
                _main._hud.SetForce(tag, 0);
            }
        }
    }
}
