namespace FactorySim.Core.Iec;

/// <summary>The start value of an array (plan 78): <c>[1, 2, 3]</c> or <c>[3(0), 5]</c>. The values fill the elements row by row, from the first.</summary>
public sealed record ArrayLiteral(IecOrigin Origin, IReadOnlyList<ArrayItem> Items) : Expression(Origin);

/// <summary>One value of an array start value, with the number of times it is repeated (<c>3(0)</c>), or null for once.</summary>
public sealed record ArrayItem(IecOrigin Origin, Expression? Count, Expression Value) : AstNode(Origin);
