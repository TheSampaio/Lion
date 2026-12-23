using Lion.Engine.Internal;

namespace Lion.Engine;

/// <summary>A cached reference to a named action evaluated by the native project input map.</summary>
/// <remarks>Resolve it once during OnAwake, not every frame. It expires on scripting runtime shutdown.</remarks>
public readonly struct InputAction
{
	private readonly ulong _handle;
	internal InputAction(ulong handle) => _handle = handle;

	/// <summary>The current zero-to-one strength from the native bindings, including its configured deadzone.</summary>
	/// <remarks>A name absent from the current action map evaluates to zero, matching native Input.</remarks>
	public float Strength => NativeApi.ReadAction(_handle);
	/// <summary>True for the native action's press edge.</summary>
	public bool WasPressed => NativeApi.InputQuery(_handle, 0).X != 0;

	/// <summary>The number of bindings in the current map; zero when the action is not mapped.</summary>
	public int BindingCount { get { Span<float> v = stackalloc float[5]; NativeApi.InputBindingQuery(_handle, 9, v); return (int)v[0]; } }

	/// <summary>The zero-to-0.99 strength below which bindings report nothing.</summary>
	public float Deadzone { get { Span<float> v = stackalloc float[5]; NativeApi.InputBindingQuery(_handle, 9, v); return v[1]; } }

	/// <summary>Reads one binding of the current map.</summary>
	public InputBinding GetBinding(int index)
	{
		Span<float> v = stackalloc float[5]; NativeApi.InputBindingQuery(_handle, 10, v, index);
		return new InputBinding((InputDevice)(int)v[0], (int)v[1], v[2], (int)v[3]);
	}

	/// <summary>Replaces this action's bindings at runtime, adding the action when the map lacks it.</summary>
	/// <remarks>Other actions keep their press-edge history. Persist the result with Input.SaveBindings.</remarks>
	/// <param name="bindings">The complete new binding list; an empty list unbinds the action.</param>
	/// <param name="deadzone">The new deadzone, or null to keep the current one.</param>
	public void SetBindings(ReadOnlySpan<InputBinding> bindings, float? deadzone = null)
	{
		float zone = deadzone ?? Deadzone;
		if (zone is < 0 or > 0.99f) throw new ArgumentOutOfRangeException(nameof(deadzone));
		Span<float> v = stackalloc float[5]; v[0] = zone;
		NativeApi.InputBindingQuery(_handle, 11, v);
		foreach (var binding in bindings)
		{
			v[0] = (int)binding.Device; v[1] = binding.Code; v[2] = binding.Scale; v[3] = binding.Gamepad;
			NativeApi.InputBindingQuery(_handle, 12, v);
		}
		NativeApi.InputBindingQuery(_handle, 13, v);
	}
}

/// <summary>The physical device family of an action binding.</summary>
public enum InputDevice
{
	/// <summary>A GLFW keyboard key code.</summary>
	Keyboard,
	/// <summary>A GLFW mouse button, 0 through 7.</summary>
	MouseButton,
	/// <summary>A normalized gamepad button, 0 through 14.</summary>
	GamepadButton,
	/// <summary>A normalized gamepad axis, 0 through 5; Scale selects its direction.</summary>
	GamepadAxis,
}

/// <summary>One physical control contributing to a named action.</summary>
/// <param name="Device">The device family.</param>
/// <param name="Code">The key, button or axis code within that family.</param>
/// <param name="Scale">Multiplies the raw value; a negative axis scale listens to the opposite direction.</param>
/// <param name="Gamepad">A gamepad slot from 0 through 15, or -1 for every connected gamepad.</param>
public readonly record struct InputBinding(InputDevice Device, int Code, float Scale = 1, int Gamepad = -1);

/// <summary>Access to Lion's native named action map on the engine thread.</summary>
public static class Input
{
	/// <summary>The pointer in Lion's centered logical screen frame.</summary>
	public static System.Numerics.Vector2 PointerPosition => NativeApi.InputQuery(0, 1);
	/// <summary>Whether the last input family was a gamepad.</summary>
	public static bool IsGamepadInput => NativeApi.InputQuery(0, 2).X != 0;
	/// <summary>Tests one of the native gamepad slots.</summary>
	public static bool IsGamepadConnected(int gamepad = 0) => NativeApi.InputQuery(0, 3, gamepad: gamepad).X != 0;
	/// <summary>Reads a normalized native gamepad button code, 0 through 14.</summary>
	public static bool GetGamepadButton(int button, int gamepad = 0) => NativeApi.InputQuery(0, 4, button, gamepad).X != 0;
	/// <summary>Reads a normalized native gamepad axis code, 0 through 5.</summary>
	public static float GetGamepadAxis(int axis, int gamepad = 0) => NativeApi.InputQuery(0, 5, axis, gamepad).X;
	/// <summary>Reads a native key code's held state. Named actions are preferred for remappable gameplay.</summary>
	public static bool GetKey(int key) => NativeApi.InputQuery(0, 6, key).X != 0;
	/// <summary>Reads the native key tap, which fires on release after a press. Use InputAction.WasPressed for a press edge.</summary>
	public static bool GetKeyTap(int key) => NativeApi.InputQuery(0, 7, key).X != 0;
	/// <summary>Reads a native mouse button's held state.</summary>
	public static bool GetMouseButton(int button) => NativeApi.InputQuery(0, 8, button).X != 0;
	/// <summary>Reports the first key, mouse button, gamepad button or half-travelled gamepad axis pressed this frame.</summary>
	/// <remarks>Poll every frame while a rebinding screen listens. Inputs already held when listening began are
	/// ignored until released and pressed again, so the key that opened the prompt is not captured.</remarks>
	public static bool TryGetPressedBinding(out InputBinding binding)
	{
		Span<float> v = stackalloc float[5];
		NativeApi.InputBindingQuery(0, 14, v);
		binding = v[0] != 0 ? new InputBinding((InputDevice)(int)v[1], (int)v[2], v[3], (int)v[4]) : default;
		return v[0] != 0;
	}

	/// <summary>Serializes the complete current action map as unsealed JSON for the game to persist.</summary>
	public static string SaveBindings() => NativeApi.HostText(20);

	/// <summary>Replaces the complete action map from text produced by SaveBindings.</summary>
	/// <exception cref="InvalidOperationException">The text is not a valid action map; the current map is kept.</exception>
	public static void LoadBindings(string json)
	{
		ArgumentNullException.ThrowIfNull(json);
		Span<float> v = stackalloc float[10];
		NativeApi.HostCommand(21, v, json);
	}

	/// <summary>Restores the project's authored Config/Input.lninput map.</summary>
	public static void ResetBindings() { Span<float> v = stackalloc float[10]; NativeApi.HostCommand(22, v); }

	/// <summary>Interns an action name once for subsequent reads without per-frame UTF-8 marshaling.</summary>
	/// <param name="name">The exact name in the project's action map.</param>
	/// <returns>A value to cache for the lifetime of the scripting session.</returns>
	public static InputAction Action(string name)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		return NativeApi.ResolveAction(name);
	}
}
