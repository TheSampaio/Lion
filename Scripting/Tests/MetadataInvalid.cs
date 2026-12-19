using Lion.Engine;

namespace Lion.Scripting.Invalid;

public sealed class ValidBeforeFailure : Behaviour;

public sealed class UnsupportedField : Behaviour
{
	[Editable] public DateTime Date;
}

[Flags] public enum ProbeFlags { None = 0, First = 1, Second = 2 }

public sealed class UnsupportedFlags : Behaviour
{
	[Editable] public ProbeFlags Flags;
}
