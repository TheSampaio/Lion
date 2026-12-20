#pragma once

#include <Lion/Platform/WindowBackend.h>

namespace Lion
{
	struct AutomationInput;

	// Wraps the real backend for a player driven by a test harness: the harness's held keys, buttons and
	// pointer are reported on top of the real devices, so gameplay reads injected input through the same
	// queries it uses for a person's, without the desktop's keyboard or cursor being touched.
	class AutomatedWindowBackend final : public WindowBackend
	{
	public:
		AutomatedWindowBackend(Scope<WindowBackend> inner, const AutomationInput& input);

		bool Initialize(WindowData* data) override;
		void Show() override { mInner->Show(); }
		void PollEvents() override { mInner->PollEvents(); }
		bool ShouldClose() const override { return mInner->ShouldClose(); }
		void RequestClose() override { mInner->RequestClose(); }
		void CancelClose() override { mInner->CancelClose(); }

		void SetDisplayTitle(const std::string& title) override { mInner->SetDisplayTitle(title); }
		void SetResizable(bool enable) override { mInner->SetResizable(enable); }
		void SetSize(uint32 width, uint32 height) override { mInner->SetSize(width, height); }
		void SetIcon(const std::string& filePath) override { mInner->SetIcon(filePath); }

		void Minimize() override { mInner->Minimize(); }
		void ToggleMaximize() override { mInner->ToggleMaximize(); }
		bool IsMaximized() const override { return mInner->IsMaximized(); }

		bool IsKeyPressed(int32 keyCode) const override;
		bool IsKeyReleased(int32 keyCode) const override;
		bool IsMouseButtonPressed(int32 button) const override;
		Vector2 GetPointerPosition() const override;
		bool IsGamepadConnected(int32 gamepad) const override { return mInner->IsGamepadConnected(gamepad); }
		std::string GetGamepadName(int32 gamepad) const override { return mInner->GetGamepadName(gamepad); }
		bool IsGamepadButtonPressed(int32 gamepad, int32 button) const override { return mInner->IsGamepadButtonPressed(gamepad, button); }
		float32 GetGamepadAxis(int32 gamepad, int32 axis) const override { return mInner->GetGamepadAxis(gamepad, axis); }

		void* GetNativeHandle() const override { return mInner->GetNativeHandle(); }

	private:
		Scope<WindowBackend> mInner;
		const AutomationInput& mInput;
	};
}
