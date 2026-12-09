namespace FactorySim.Core.Iec;

/// <summary>What a unit of a project is for the binder (plan 76). Plan 77 adds functions and data types.</summary>
public enum PouKind
{
    /// <summary>A <c>PROGRAM</c>: it runs by itself and has one set of variables.</summary>
    Program,

    /// <summary>A <c>FUNCTION_BLOCK</c>: it runs when an instance of it is called, and every instance has its own variables.</summary>
    FunctionBlock,

    /// <summary>A <c>FUNCTION</c> (plan 77): it runs when it is called in an expression, has its own variables for that call only, and gives a value.</summary>
    Function,

    /// <summary>The data types of a unit (plan 77): <c>TYPE … END_TYPE</c>, one type or more. Nothing runs.</summary>
    DataType,

    /// <summary>A list of global variables (plan 78): <c>VAR_GLOBAL</c> blocks, one list per unit. Nothing runs; its variables join the external symbols of every other unit.</summary>
    GlobalList,
}
