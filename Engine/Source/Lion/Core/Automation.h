#pragma once

#include <Lion/Math/Vector2.h>

#include <bitset>

namespace Lion
{
	// Input a test harness holds down, reported on top of the real devices.
	struct AutomationInput
	{
		std::bitset<GLFW_KEY_LAST + 1> keys;
		std::bitset<GLFW_MOUSE_BUTTON_LAST + 1> buttons;
		bool hasPointer = false;
		Vector2 pointer;  // Window pixels, the space the backend reports.
	};

	// Lets a local test harness, such as the Lion MCP server, drive a standalone player: hold input, wait
	// for frames, query the live scene, read the log and capture the drawn frame.
	//
	// A player serves it only when started with LION_AUTOMATION_PIPE naming a pipe, and never in the editor
	// or in Shipping, where it compiles to nothing, so a shipped game carries no remote control. The pipe is
	// local-only, single-client and readable only by the user who started the player; its name is a random
	// secret the harness chose. Requests are JSON lines served on the main thread between frames, one at a
	// time, so gameplay never runs concurrently with a request.
	class Automation
	{
	public:
		// The input to inject when this process is to be automated, or null. The window backend asks while it
		// is created, before Start.
		static const AutomationInput* GetInjectedInput();

		// Whether the pipe is open, which also keeps the player's startup splash out of the harness's way.
		static bool IsActive();

		static void Start();
		static void Stop();

		// Serves waiting requests. Runs after events are polled and before input is evaluated, so held input
		// counts from the frame that follows the request.
		static void BeginFrame();

		// Completes frame waits and captures. Runs once the frame is drawn, before it is presented.
		static void EndFrame();
	};
}
