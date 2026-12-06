namespace FactorySim.Core.Iec;

/// <summary>The edge between the program and the world: the inputs are copied in before a scan and the outputs are copied out after it.</summary>
public interface IPlcProcessImage
{
    /// <summary>Called before the statements run: write the inputs into the external variables.</summary>
    void ReadInputs(PlcValues values);

    /// <summary>Called after the statements ran, also when the program stopped halfway (what it had written so far): read the outputs.</summary>
    void WriteOutputs(PlcValues values);
}
