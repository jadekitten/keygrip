namespace KeyGrip.Core;

public enum RebindOutcome
{
    Bound,
    Swapped,
    Unchanged,
    Reserved,
}

public readonly record struct RebindResult(RebindOutcome Outcome, PadControl? SwappedWith);

public static class MappingEditor
{
    /// <summary>
    /// Assigns a key to a control. If the key is already used, the two controls swap keys,
    /// keeping every control bound to exactly one unique key.
    /// </summary>
    public static RebindResult Rebind(
        IDictionary<PadControl, KeyBinding> bindings,
        PadControl target,
        KeyBinding newBinding,
        KeyId? forbiddenKey = null)
    {
        if (KeyNames.IsEscape(newBinding) || (forbiddenKey.HasValue && newBinding.Id == forbiddenKey.Value))
        {
            return new RebindResult(RebindOutcome.Reserved, null);
        }

        if (!bindings.TryGetValue(target, out var oldBinding))
        {
            bindings[target] = newBinding;
            return new RebindResult(RebindOutcome.Bound, null);
        }

        PadControl? existingOwner = null;
        foreach (var pair in bindings)
        {
            if (pair.Value.Id == newBinding.Id)
            {
                existingOwner = pair.Key;
                break;
            }
        }

        if (existingOwner == target)
        {
            bindings[target] = newBinding;
            return new RebindResult(RebindOutcome.Unchanged, null);
        }

        bindings[target] = newBinding;
        if (existingOwner.HasValue)
        {
            bindings[existingOwner.Value] = oldBinding;
            return new RebindResult(RebindOutcome.Swapped, existingOwner);
        }

        return new RebindResult(RebindOutcome.Bound, null);
    }
}
