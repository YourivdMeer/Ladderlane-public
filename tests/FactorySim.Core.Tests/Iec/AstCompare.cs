using System.Collections;
using System.Reflection;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Compares two syntax trees by structure and value: the <c>Origin</c> of every node is ignored, lists are compared
/// element by element, and a literal is compared by what it says. The ordinary <c>==</c> of a record would compare
/// lists by reference and positions as well.
/// </summary>
internal static class AstCompare
{
    public static bool Same(object? a, object? b) => Difference(a, b, "root") is null;

    /// <summary>The path of the first difference, or null when the trees are the same.</summary>
    public static string? Difference(object? a, object? b, string path)
    {
        if (a is null || b is null)
        {
            return a is null && b is null ? null : $"{path}: {a ?? "null"} vs {b ?? "null"}";
        }

        if (a is string || a.GetType().IsPrimitive || a.GetType().IsEnum)
        {
            return a.Equals(b) ? null : $"{path}: {a} vs {b}";
        }

        if (a is IEnumerable listA && b is IEnumerable listB)
        {
            List<object?> left = listA.Cast<object?>().ToList();
            List<object?> right = listB.Cast<object?>().ToList();
            if (left.Count != right.Count)
            {
                return $"{path}: {left.Count} items vs {right.Count} items";
            }

            for (int i = 0; i < left.Count; i++)
            {
                string? inner = Difference(left[i], right[i], $"{path}[{i}]");
                if (inner is not null)
                {
                    return inner;
                }
            }

            return null;
        }

        if (a.GetType() != b.GetType())
        {
            return $"{path}: {a.GetType().Name} vs {b.GetType().Name}";
        }

        foreach (PropertyInfo property in a.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.Name is "Origin" or "EqualityContract" || property.GetIndexParameters().Length > 0)
            {
                continue;
            }

            string? difference = Difference(property.GetValue(a), property.GetValue(b), $"{path}.{property.Name}");
            if (difference is not null)
            {
                return difference;
            }
        }

        return null;
    }
}
