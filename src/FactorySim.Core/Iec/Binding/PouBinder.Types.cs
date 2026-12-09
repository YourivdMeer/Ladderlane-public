namespace FactorySim.Core.Iec;

/// <summary>Plan 77: the names of enumeration members, and the assignment of a whole structure.</summary>
internal sealed partial class PouBinder
{
    /// <summary>
    /// A name that is a member of an enumeration, as a constant of that enumeration: <c>Red</c>, or <c>Color.Red</c> with the type in front. Null when the name is no
    /// member (the caller goes on to report what is wrong); <see cref="BoundInvalid"/> after a message (a member that two enumerations have, or one that does not exist).
    /// A variable with the name of a member wins: the caller looks for variables first.
    /// </summary>
    private BoundExpression? EnumConstant(NameExpression name)
    {
        if (name.Parts.Count == 1)
        {
            string member = name.Parts[0];
            if (_ownEnum is not null && MemberOf(_ownEnum, member) is { } own)
            {
                return new BoundConstant(name.Origin, _ownEnum, own.Value);
            }

            if (_blocks is null)
            {
                return null;
            }

            IReadOnlyList<TypeEntry> owners = _blocks.EnumsWithMember(member);
            if (owners.Count == 0)
            {
                return null;
            }

            if (owners.Count > 1)
            {
                Report(IecCodes.EnumMemberAmbiguous, name.Origin, member, string.Join(", ", owners.Select(e => e.Name)), owners[0].Name + "." + member);
                return new BoundInvalid(name.Origin);
            }

            TypeInfo? info = _blocks.Resolve(owners[0], name.Origin, _diagnostics);
            return info is { Type.IsEnum: true } && MemberOf(info.Type, member) is { } found
                ? new BoundConstant(name.Origin, info.Type, found.Value)
                : new BoundInvalid(name.Origin);
        }

        if (name.Parts.Count == 2)
        {
            string typeName = name.Parts[0];
            string member = name.Parts[1];
            IecType? type = null;
            if (_ownEnum is not null && _ownEnum.Name.Equals(typeName, StringComparison.OrdinalIgnoreCase))
            {
                type = _ownEnum;
            }
            else if (_blocks?.FindType(typeName) is { } entry)
            {
                TypeInfo? info = _blocks.Resolve(entry, name.Origin, _diagnostics);
                if (info is null)
                {
                    return new BoundInvalid(name.Origin);
                }

                type = info.Type;
            }

            if (type is null || !type.IsEnum)
            {
                return null;
            }

            if (MemberOf(type, member) is not { } found)
            {
                Report(IecCodes.EnumNoSuchMember, name.Origin, type.Name, member, string.Join(", ", type.Members.Select(m => m.Name)));
                return new BoundInvalid(name.Origin);
            }

            return new BoundConstant(name.Origin, type, found.Value);
        }

        return null;
    }

    private static IecEnumMember? MemberOf(IecType type, string member) =>
        type.Members.FirstOrDefault(m => m.Name.Equals(member, StringComparison.OrdinalIgnoreCase));

    /// <summary>A member of the enumeration written the way it is used (<c>Color.Red</c>), for a message; the name of the type when it has no member.</summary>
    private static string EnumExample(IecType type) => type.Members.Count > 0 ? type.Name + "." + type.Members[0].Name : type.Name;

    /// <summary>
    /// <c>b := a;</c> with a structure or an array for <c>b</c>: the value must be a variable of the same type, and every field or element goes over into the same
    /// place of the target. A structure from an instance (<c>inst.stCount</c>) or an element of an array with a fixed index (<c>p[2]</c>) is a variable too.
    /// </summary>
    private BoundStatement? BindAggregateAssignment(AssignmentStatement assignment, VariableSlot target)
    {
        string mismatch = target.Type.IsArray ? IecCodes.ArrayTypeMismatch : IecCodes.StructTypeMismatch;
        VariableSlot? source = null;
        if (assignment.Value is NameExpression name && FindSlot(name) is not null)
        {
            source = ResolveSlot(name);
        }
        else if (assignment.Value is AccessExpression access)
        {
            AccessPath? path = ResolveAccess(access);
            if (path is null)
            {
                return null;
            }

            if (!path.IsPlain)
            {
                Use(path.Slot);
                ReportConstruct("structure with a variable index", access.Origin);
                return null;
            }

            source = path.Slot;
        }
        else
        {
            BoundExpression value = BindExpression(assignment.Value);
            if (!value.Type.IsUnknown)
            {
                Report(mismatch, assignment.Value.Origin, value.Type.Name, target.Type.Name);
            }

            return null;
        }

        if (source is null)
        {
            return null;
        }

        Use(source);
        if (source.Type.IsBlock)
        {
            Report(IecCodes.BlockIsNoValue, assignment.Value.Origin, source.FullName);
            return null;
        }

        if (source.Type.Kind != target.Type.Kind)
        {
            if (!source.Type.IsUnknown)
            {
                Report(mismatch, assignment.Value.Origin, source.Type.Name, target.Type.Name);
            }

            return null;
        }

        if (source.Type != target.Type)
        {
            Report(mismatch, assignment.Value.Origin, source.Type.Name, target.Type.Name);
            return null;
        }

        var copies = new List<BoundStatement>();
        foreach ((string suffix, IecType type, object? _) in Flatten(target.Type))
        {
            if (type.IsPlaceholder || type.IsUnknown)
            {
                continue;
            }

            copies.Add(new BoundAssignment(assignment.Origin, SlotAt(target, suffix), new BoundVariable(assignment.Origin, type, SlotAt(source, suffix))));
        }

        return new BoundSequence(assignment.Origin, copies);
    }
}
