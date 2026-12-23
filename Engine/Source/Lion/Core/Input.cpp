#include "Engine.h"
#include "Input.h"

#include <Lion/Core/Vault.h>
#include <Lion/Core/Window.h>
#include <Lion/Signal/EventDispatcher.h>
#include <Lion/Signal/EventInput.h>

#include <nlohmann/json.hpp>

#include <algorithm>
#include <array>
#include <bitset>
#include <filesystem>
#include <fstream>
#include <optional>

namespace Lion
{
	Input* Input::sInstance = nullptr;
	bool Input::sControlKeys[GLFW_KEY_LAST + 1] = { false };
	bool Input::sAnyKeyPressed = false;
	bool Input::sAnyKeyPressedPrevious = false;
	bool Input::sAnyKeyTapped = false;
	bool Input::sAnyKeyEventPending = false;
	Vector2 Input::sPointerViewportPosition;
	Size Input::sPointerViewportSize;
	std::vector<InputAction> Input::sActions;
	std::unordered_map<std::string, float32> Input::sActionStrengths;
	std::unordered_map<std::string, float32> Input::sPreviousActionStrengths;
	InputMethod Input::sLastInputMethod = InputMethod::KeyboardMouse;
	bool Input::sGamepadInputActive = false;

	namespace
	{
		const char8* DeviceName(InputDevice device)
		{
			switch (device)
			{
				case InputDevice::Keyboard:      return "keyboard";
				case InputDevice::MouseButton:   return "mouse_button";
				case InputDevice::GamepadButton: return "gamepad_button";
				case InputDevice::GamepadAxis:   return "gamepad_axis";
			}

			return "keyboard";
		}

		InputDevice ParseDevice(const std::string& name)
		{
			if (name == "mouse_button")   return InputDevice::MouseButton;
			if (name == "gamepad_button") return InputDevice::GamepadButton;
			if (name == "gamepad_axis")   return InputDevice::GamepadAxis;
			return InputDevice::Keyboard;
		}

		// Everything a rebinding capture can report, read only while a capture is armed.
		struct CaptureSnapshot
		{
			std::bitset<GLFW_KEY_LAST + 1> keys;
			std::bitset<GLFW_MOUSE_BUTTON_LAST + 1> mouse;
			std::array<std::bitset<GLFW_GAMEPAD_BUTTON_LAST + 1>, GLFW_JOYSTICK_LAST + 1> buttons;
			std::array<std::array<int8, GLFW_GAMEPAD_AXIS_LAST + 1>, GLFW_JOYSTICK_LAST + 1> axes{};  // -1, 0 or +1
		};

		CaptureSnapshot sCaptureSnapshot;
		bool sCaptureArmed = false;
		bool sCaptureHasSnapshot = false;
		std::optional<InputBinding> sPressedBinding;

		CaptureSnapshot ReadCaptureSnapshot()
		{
			constexpr float32 kHalfTravel = 0.5f;
			CaptureSnapshot snapshot;
			for (int32 key = GLFW_KEY_SPACE; key <= GLFW_KEY_LAST; ++key)
				snapshot.keys[key] = Window::IsKeyPressed(key);
			for (int32 button = 0; button <= GLFW_MOUSE_BUTTON_LAST; ++button)
				snapshot.mouse[button] = Window::IsMouseButtonPressed(button);
			for (int32 gamepad = 0; gamepad <= GLFW_JOYSTICK_LAST; ++gamepad)
			{
				if (!Window::IsGamepadConnected(gamepad))
					continue;
				for (int32 button = 0; button <= GLFW_GAMEPAD_BUTTON_LAST; ++button)
					snapshot.buttons[gamepad][button] = Window::IsGamepadButtonPressed(gamepad, button);
				for (int32 axis = 0; axis <= GLFW_GAMEPAD_AXIS_LAST; ++axis)
				{
					float32 value = Window::GetGamepadAxis(gamepad, axis);
					// Triggers rest at -1; measure their travel from there, like action evaluation does.
					if (axis == GLFW_GAMEPAD_AXIS_LEFT_TRIGGER || axis == GLFW_GAMEPAD_AXIS_RIGHT_TRIGGER)
						value = (value + 1.0f) * 0.5f;
					snapshot.axes[gamepad][axis] = value > kHalfTravel ? 1 : value < -kHalfTravel ? -1 : 0;
				}
			}
			return snapshot;
		}

		std::optional<InputBinding> FirstNewPress(const CaptureSnapshot& previous, const CaptureSnapshot& current)
		{
			for (int32 key = GLFW_KEY_SPACE; key <= GLFW_KEY_LAST; ++key)
				if (current.keys[key] && !previous.keys[key]) return InputBinding{ InputDevice::Keyboard, key };
			for (int32 button = 0; button <= GLFW_MOUSE_BUTTON_LAST; ++button)
				if (current.mouse[button] && !previous.mouse[button]) return InputBinding{ InputDevice::MouseButton, button };
			for (int32 gamepad = 0; gamepad <= GLFW_JOYSTICK_LAST; ++gamepad)
			{
				for (int32 button = 0; button <= GLFW_GAMEPAD_BUTTON_LAST; ++button)
					if (current.buttons[gamepad][button] && !previous.buttons[gamepad][button])
						return InputBinding{ InputDevice::GamepadButton, button };
				for (int32 axis = 0; axis <= GLFW_GAMEPAD_AXIS_LAST; ++axis)
				{
					const int8 direction = current.axes[gamepad][axis];
					if (direction != 0 && direction != previous.axes[gamepad][axis])
						return InputBinding{ InputDevice::GamepadAxis, axis, static_cast<float32>(direction) };
				}
			}
			return std::nullopt;
		}
	}

    void Input::New()
    {
        sInstance = new Input();
    }

    void Input::Delete()
    {
        delete sInstance;
        sInstance = nullptr;
    }

	bool Input::GetKeyPress(KeyCode keyCode)
	{
		if (keyCode == KeyCode::AnyKey)
			return sAnyKeyPressed;

		return Window::IsKeyPressed(static_cast<int32>(keyCode));
	}

	bool Input::GetKeyRelease(KeyCode keyCode)
	{
		if (keyCode == KeyCode::AnyKey)
			return !sAnyKeyPressed;

		return Window::IsKeyReleased(static_cast<int32>(keyCode));
	}

	bool Input::GetKeyTap(KeyCode keyCode)
	{
		if (keyCode == KeyCode::AnyKey)
			return sAnyKeyTapped;

		const int32 keyCodeId = static_cast<int32>(keyCode);

		if (keyCodeId < 0 || keyCodeId > GLFW_KEY_LAST)
			return false;

        if (GetKeyPress(keyCode))
            sControlKeys[keyCodeId] = true;

        if (GetKeyRelease(keyCode) && sControlKeys[keyCodeId])
        {
            sControlKeys[keyCodeId] = false;
            return true;
        }

		return false;
	}

	bool Input::IsAnyKeyPressed()
	{
		for (int32 key = GLFW_KEY_SPACE; key <= GLFW_KEY_LAST; ++key)
			if (Window::IsKeyPressed(key))
				return true;

		for (int32 button = GLFW_MOUSE_BUTTON_1; button <= GLFW_MOUSE_BUTTON_LAST; ++button)
			if (Window::IsMouseButtonPressed(button))
				return true;

		for (int32 gamepad = 0; gamepad <= GLFW_JOYSTICK_LAST; ++gamepad)
		{
			if (!Window::IsGamepadConnected(gamepad))
				continue;

			for (int32 button = GLFW_GAMEPAD_BUTTON_A; button <= GLFW_GAMEPAD_BUTTON_LAST; ++button)
				if (Window::IsGamepadButtonPressed(gamepad, button))
					return true;
		}

		return false;
	}

	bool Input::GetMouseButtonPress(int32 button)
	{
		return Window::IsMouseButtonPressed(button);
	}

	Vector2 Input::GetPointerPosition()
	{
		const Vector2 pointer = Window::GetPointerPosition();
		const Size windowSize = Window::GetSize();
		const float32 viewportWidth = sPointerViewportSize.width > 0.0f
			? sPointerViewportSize.width : windowSize.width;
		const float32 viewportHeight = sPointerViewportSize.height > 0.0f
			? sPointerViewportSize.height : windowSize.height;

		if (viewportWidth <= 0.0f || viewportHeight <= 0.0f)
			return Vector2();

		const float32 x = (pointer.x - sPointerViewportPosition.x) / viewportWidth;
		const float32 y = (pointer.y - sPointerViewportPosition.y) / viewportHeight;
		return Vector2(
			(x - 0.5f) * static_cast<float32>(Window::kDefaultViewportWidth),
			(0.5f - y) * static_cast<float32>(Window::kDefaultViewportHeight));
	}

	Vector2 Input::GetWindowPointer(const Vector2& pointer)
	{
		const Size windowSize = Window::GetSize();
		const float32 viewportWidth = sPointerViewportSize.width > 0.0f
			? sPointerViewportSize.width : windowSize.width;
		const float32 viewportHeight = sPointerViewportSize.height > 0.0f
			? sPointerViewportSize.height : windowSize.height;
		const float32 x = pointer.x / static_cast<float32>(Window::kDefaultViewportWidth) + 0.5f;
		const float32 y = 0.5f - pointer.y / static_cast<float32>(Window::kDefaultViewportHeight);
		return Vector2(sPointerViewportPosition.x + x * viewportWidth, sPointerViewportPosition.y + y * viewportHeight);
	}

	void Input::SetPointerViewport(const Vector2& position, const Size& size)
	{
		sPointerViewportPosition = position;
		sPointerViewportSize.width = size.width;
		sPointerViewportSize.height = size.height;
	}

	bool Input::IsGamepadConnected(int32 gamepad)
	{
		return Window::IsGamepadConnected(gamepad);
	}

	std::string Input::GetGamepadName(int32 gamepad)
	{
		return Window::GetGamepadName(gamepad);
	}

	bool Input::GetGamepadButtonPress(GamepadButton button, int32 gamepad)
	{
		return Window::IsGamepadButtonPressed(gamepad, static_cast<int32>(button));
	}

	float32 Input::GetGamepadAxis(GamepadAxis axis, int32 gamepad)
	{
		return Window::GetGamepadAxis(gamepad, static_cast<int32>(axis));
	}

	InputMethod Input::GetLastInputMethod()
	{
		return sLastInputMethod;
	}

	bool Input::HasGamepadInput()
	{
		constexpr float32 kStickDeadzone = 0.25f;

		for (int32 gamepad = 0; gamepad <= GLFW_JOYSTICK_LAST; ++gamepad)
		{
			if (!Window::IsGamepadConnected(gamepad))
				continue;

			for (int32 button = GLFW_GAMEPAD_BUTTON_A; button <= GLFW_GAMEPAD_BUTTON_LAST; ++button)
				if (Window::IsGamepadButtonPressed(gamepad, button))
					return true;

			for (int32 axis = GLFW_GAMEPAD_AXIS_LEFT_X; axis <= GLFW_GAMEPAD_AXIS_RIGHT_Y; ++axis)
				if (std::abs(Window::GetGamepadAxis(gamepad, axis)) >= kStickDeadzone)
					return true;

			for (int32 axis = GLFW_GAMEPAD_AXIS_LEFT_TRIGGER;
				axis <= GLFW_GAMEPAD_AXIS_RIGHT_TRIGGER; ++axis)
				if (Window::GetGamepadAxis(gamepad, axis) >= -1.0f + kStickDeadzone * 2.0f)
					return true;
		}

		return false;
	}

	float32 Input::EvaluateAction(const InputAction& action)
	{
		float32 strength = 0.0f;

		for (const InputBinding& binding : action.bindings)
		{
			float32 value = 0.0f;

			switch (binding.device)
			{
				case InputDevice::Keyboard:
					value = Window::IsKeyPressed(binding.code) ? 1.0f : 0.0f;
					break;

				case InputDevice::MouseButton:
					value = Window::IsMouseButtonPressed(binding.code) ? 1.0f : 0.0f;
					break;

				case InputDevice::GamepadButton:
				{
					const int32 first = binding.gamepad < 0 ? 0 : binding.gamepad;
					const int32 last = binding.gamepad < 0 ? 15 : binding.gamepad;

					for (int32 gamepad = first; gamepad <= last && value == 0.0f; ++gamepad)
						value = Window::IsGamepadButtonPressed(gamepad, binding.code) ? 1.0f : 0.0f;
					break;
				}

				case InputDevice::GamepadAxis:
				{
					const int32 first = binding.gamepad < 0 ? 0 : binding.gamepad;
					const int32 last = binding.gamepad < 0 ? 15 : binding.gamepad;

					for (int32 gamepad = first; gamepad <= last; ++gamepad)
					{
						if (!Window::IsGamepadConnected(gamepad))
							continue;

						float32 axis = Window::GetGamepadAxis(gamepad, binding.code);

						// GLFW exposes triggers as -1..1 while sticks are centered at zero. Project actions
						// speak the useful 0..1 range for both kinds.
						if (binding.code == GLFW_GAMEPAD_AXIS_LEFT_TRIGGER
							|| binding.code == GLFW_GAMEPAD_AXIS_RIGHT_TRIGGER)
							axis = (axis + 1.0f) * 0.5f;

						value = std::max(value, std::max(0.0f, axis * binding.scale));
					}
					break;
				}
			}

			if (binding.device != InputDevice::GamepadAxis)
				value = std::max(0.0f, value * binding.scale);

			const float32 deadzone = std::clamp(action.deadzone, 0.0f, 0.99f);
			value = value <= deadzone ? 0.0f : (value - deadzone) / (1.0f - deadzone);
			strength = std::max(strength, std::clamp(value, 0.0f, 1.0f));
		}

		return strength;
	}

	void Input::Update()
	{
		const bool gamepadInputActive = HasGamepadInput();

		if (gamepadInputActive && !sGamepadInputActive)
			sLastInputMethod = InputMethod::Gamepad;

		sGamepadInputActive = gamepadInputActive;
		sAnyKeyPressedPrevious = sAnyKeyPressed;
		sAnyKeyPressed = IsAnyKeyPressed();
		sAnyKeyTapped = sAnyKeyEventPending || (sAnyKeyPressed && !sAnyKeyPressedPrevious);
		sAnyKeyEventPending = false;
		sPreviousActionStrengths = sActionStrengths;
		sActionStrengths.clear();

		for (const InputAction& action : sActions)
			sActionStrengths[action.name] = EvaluateAction(action);

		// The capture scans every device, so it runs only while a game is polling for it. Its first armed
		// frame records a baseline; inputs held then report nothing until released and pressed again.
		sPressedBinding.reset();
		if (sCaptureArmed)
		{
			CaptureSnapshot current = ReadCaptureSnapshot();
			if (sCaptureHasSnapshot)
				sPressedBinding = FirstNewPress(sCaptureSnapshot, current);
			sCaptureSnapshot = current;
		}
		sCaptureHasSnapshot = sCaptureArmed;
		sCaptureArmed = false;
	}

	bool Input::GetPressedBinding(InputBinding& binding)
	{
		sCaptureArmed = true;
		if (!sPressedBinding)
			return false;
		binding = *sPressedBinding;
		return true;
	}

	void Input::OnEvent(Event& event)
	{
		EventDispatcher dispatcher(event);
		dispatcher.Bind<EventInputKeyboardPress>([](const EventInputKeyboardPress&)
		{
			sLastInputMethod = InputMethod::KeyboardMouse;
			sAnyKeyEventPending = true;
			return false;
		});
		dispatcher.Bind<EventInputMouseMove>([](const EventInputMouseMove&)
		{
			sLastInputMethod = InputMethod::KeyboardMouse;
			return false;
		});
		dispatcher.Bind<EventInputMousePress>([](const EventInputMousePress&)
		{
			sLastInputMethod = InputMethod::KeyboardMouse;
			sAnyKeyEventPending = true;
			return false;
		});
		dispatcher.Bind<EventInputMouseScroll>([](const EventInputMouseScroll&)
		{
			sLastInputMethod = InputMethod::KeyboardMouse;
			return false;
		});
	}

	float32 Input::GetActionStrength(const std::string& action)
	{
		const auto found = sActionStrengths.find(action);
		return found == sActionStrengths.end() ? 0.0f : found->second;
	}

	bool Input::GetActionPress(const std::string& action)
	{
		return GetActionStrength(action) > 0.0f;
	}

	bool Input::GetActionTap(const std::string& action)
	{
		const auto previous = sPreviousActionStrengths.find(action);
		return GetActionStrength(action) > 0.0f
			&& (previous == sPreviousActionStrengths.end() || previous->second <= 0.0f);
	}

	const std::vector<InputAction>& Input::GetActionMap()
	{
		return sActions;
	}

	void Input::SetActionMap(const std::vector<InputAction>& actions)
	{
		sActions = actions;
		sActionStrengths.clear();
		sPreviousActionStrengths.clear();
	}

	void Input::SetAction(const InputAction& action)
	{
		const auto found = std::find_if(sActions.begin(), sActions.end(),
			[&](const InputAction& candidate) { return candidate.name == action.name; });
		if (found != sActions.end())
			*found = action;
		else
			sActions.push_back(action);
	}

	bool Input::LoadActionMap(const std::string& path)
	{
		std::ifstream file(path);

		if (!file.is_open())
			return false;

		std::stringstream buffer;
		buffer << file.rdbuf();

		std::vector<InputAction> actions;
		if (!ParseActionMap(Vault::Unseal(buffer.str()), actions))
			return false;

		SetActionMap(actions);
		return true;
	}

	bool Input::ParseActionMap(const std::string& text, std::vector<InputAction>& result)
	{
		try
		{
			const nlohmann::json root = nlohmann::json::parse(text);
			std::vector<InputAction> actions;

			for (const auto& value : root.value("actions", nlohmann::json::array()))
			{
				InputAction action;
				action.name = value.value("name", std::string());
				action.deadzone = value.value("deadzone", 0.2f);

				if (action.name.empty())
					continue;

				for (const auto& item : value.value("bindings", nlohmann::json::array()))
					action.bindings.push_back({
						ParseDevice(item.value("device", std::string("keyboard"))),
						item.value("code", 0),
						item.value("scale", 1.0f),
						item.value("gamepad", -1)
					});

				actions.push_back(std::move(action));
			}

			result = std::move(actions);
			return true;
		}
		catch (const std::exception&)
		{
			return false;
		}
	}

	bool Input::SaveActionMap(const std::string& path, const std::vector<InputAction>& actions)
	{
		std::error_code error;
		const std::filesystem::path filePath(path);
		std::filesystem::create_directories(filePath.parent_path(), error);
		std::ofstream file(filePath, std::ios::trunc);

		if (!file.is_open())
			return false;

		// Input maps are authored engine assets just like scenes: save them wearing the same Vault seal.
		// Loading accepts both sealed and plaintext content, so older projects migrate on their next save.
		file << Vault::Seal(SerializeActionMap(actions));
		return file.good();
	}

	std::string Input::SerializeActionMap(const std::vector<InputAction>& actions)
	{
		nlohmann::json root;
		root["actions"] = nlohmann::json::array();

		for (const InputAction& action : actions)
		{
			nlohmann::json value;
			value["name"] = action.name;
			value["deadzone"] = action.deadzone;
			value["bindings"] = nlohmann::json::array();

			for (const InputBinding& binding : action.bindings)
				value["bindings"].push_back({
					{ "device", DeviceName(binding.device) },
					{ "code", binding.code },
					{ "scale", binding.scale },
					{ "gamepad", binding.gamepad }
				});

			root["actions"].push_back(std::move(value));
		}

		return root.dump(2);
	}
}
