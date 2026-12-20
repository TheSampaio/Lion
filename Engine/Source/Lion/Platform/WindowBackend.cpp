#include "Engine.h"
#include "WindowBackend.h"

#include <Lion/Core/Automation.h>
#include <Lion/Platform/AutomatedWindowBackend.h>
#include <Lion/Platform/GlfwWindow.h>

namespace Lion
{
	Scope<WindowBackend> WindowBackend::Create()
	{
		// GLFW is currently the only windowing backend; it serves both OpenGL and Vulkan.
		Scope<WindowBackend> backend = MakeScope<GlfwWindow>();

		if (const AutomationInput* input = Automation::GetInjectedInput())
			return MakeScope<AutomatedWindowBackend>(std::move(backend), *input);

		return backend;
	}
}
