#include "Engine.h"
#include "AutomatedWindowBackend.h"

#include <Lion/Core/Automation.h>

namespace Lion
{
	AutomatedWindowBackend::AutomatedWindowBackend(Scope<WindowBackend> inner, const AutomationInput& input)
		: mInner(std::move(inner)), mInput(input)
	{
	}

	bool AutomatedWindowBackend::Initialize(WindowData* data)
	{
		data->focusOnShow = false;
		return mInner->Initialize(data);
	}

	bool AutomatedWindowBackend::IsKeyPressed(int32 keyCode) const
	{
		const bool injected = keyCode >= 0 && keyCode < static_cast<int32>(mInput.keys.size()) && mInput.keys[keyCode];
		return injected || mInner->IsKeyPressed(keyCode);
	}

	bool AutomatedWindowBackend::IsKeyReleased(int32 keyCode) const
	{
		return !IsKeyPressed(keyCode);
	}

	bool AutomatedWindowBackend::IsMouseButtonPressed(int32 button) const
	{
		const bool injected = button >= 0 && button < static_cast<int32>(mInput.buttons.size()) && mInput.buttons[button];
		return injected || mInner->IsMouseButtonPressed(button);
	}

	Vector2 AutomatedWindowBackend::GetPointerPosition() const
	{
		return mInput.hasPointer ? mInput.pointer : mInner->GetPointerPosition();
	}
}
