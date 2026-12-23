#include "Engine.h"
#include "Automation.h"

#ifndef LN_SHIPPING

#include <Lion/Core/Application.h>
#include <Lion/Core/Input.h>
#include <Lion/Core/Log.h>
#include <Lion/Core/Version.h>
#include <Lion/Core/Window.h>
#include <Lion/Logic/Component.h>
#include <Lion/Logic/Entity.h>
#include <Lion/Logic/Scene.h>
#include <Lion/Logic/SceneManager.h>
#include <Lion/Logic/SceneSerializer.h>
#include <Lion/Render/RenderCommand.h>

#include <nlohmann/json.hpp>

#include <algorithm>
#include <cctype>
#include <chrono>
#include <optional>

#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <Windows.h>
#include <sddl.h>

namespace Lion
{
	namespace
	{
		using Json = nlohmann::json;
		using SteadyClock = std::chrono::steady_clock;

		constexpr const char8* kPipeVariable = "LION_AUTOMATION_PIPE";
		constexpr size_t kMaxRequestBytes = 1 << 20;
		constexpr int32 kMaxWaitFrames = 36000;
		constexpr int32 kMaxWaitMilliseconds = 120000;
		constexpr int32 kMaxEntities = 500;
		constexpr int32 kMaxLogEntries = 1000;

		enum class Deferred { None, Wait, Capture };

		struct State
		{
			bool requested = false;
			std::wstring pipeName;
			HANDLE pipe = INVALID_HANDLE_VALUE;
			bool connected = false;
			std::string inbox;
			AutomationInput input;
			int64 frame = 0;

			Deferred deferred = Deferred::None;
			Json deferredId;
			int64 waitFrame = 0;
			SteadyClock::time_point waitDeadline;
		};

		State& GetState()
		{
			static State state;
			return state;
		}

		// A name the harness made up: short, plain and unguessable, never a path.
		std::optional<std::wstring> ReadPipeName()
		{
			char8 value[128] = {};
			const DWORD length = GetEnvironmentVariableA(kPipeVariable, value, sizeof(value));
			if (length == 0 || length >= sizeof(value))
				return std::nullopt;

			const std::string name(value, length);
			const bool valid = name.size() >= 16 && name.size() <= 80 && std::all_of(name.begin(), name.end(),
				[](char8 c) { return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-'; });
			if (!valid)
				return std::nullopt;

			return L"\\\\.\\pipe\\" + std::wstring(name.begin(), name.end());
		}

		// Only the user running the player may open the pipe. The default descriptor would also let any
		// account read it.
		bool MakeOwnerOnlyDescriptor(PSECURITY_DESCRIPTOR& descriptor)
		{
			HANDLE token = nullptr;
			if (!OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &token))
				return false;

			DWORD size = 0;
			GetTokenInformation(token, TokenUser, nullptr, 0, &size);
			std::vector<uint8> buffer(size);
			const bool queried = size > 0 && GetTokenInformation(token, TokenUser, buffer.data(), size, &size);
			CloseHandle(token);
			if (!queried)
				return false;

			LPWSTR sid = nullptr;
			if (!ConvertSidToStringSidW(reinterpret_cast<TOKEN_USER*>(buffer.data())->User.Sid, &sid))
				return false;

			const std::wstring sddl = L"D:P(A;;GA;;;" + std::wstring(sid) + L")";
			LocalFree(sid);
			return ConvertStringSecurityDescriptorToSecurityDescriptorW(sddl.c_str(), SDDL_REVISION_1, &descriptor, nullptr);
		}

		void SetWaiting(HANDLE pipe, bool wait)
		{
			DWORD mode = PIPE_READMODE_BYTE | (wait ? PIPE_WAIT : PIPE_NOWAIT);
			SetNamedPipeHandleState(pipe, &mode, nullptr, nullptr);
		}

		bool WriteAll(const void* data, size_t size)
		{
			State& state = GetState();
			const auto* bytes = static_cast<const uint8*>(data);

			while (size > 0)
			{
				DWORD written = 0;
				const DWORD chunk = static_cast<DWORD>(std::min<size_t>(size, 1 << 20));
				if (!WriteFile(state.pipe, bytes, chunk, &written, nullptr) || written == 0)
					return false;
				bytes += written;
				size -= written;
			}

			return true;
		}

		void Disconnect()
		{
			State& state = GetState();
			FlushFileBuffers(state.pipe);
			DisconnectNamedPipe(state.pipe);
			SetWaiting(state.pipe, false);
			state.connected = false;
			state.inbox.clear();
			state.deferred = Deferred::None;
			// Nothing stays held for a harness that is gone.
			state.input = AutomationInput{};
		}

		void Respond(Json response, const void* payload = nullptr, size_t payloadSize = 0)
		{
			const std::string line = response.dump(-1, ' ', false, Json::error_handler_t::replace) + "\n";
			if (!WriteAll(line.data(), line.size()) || (payloadSize > 0 && !WriteAll(payload, payloadSize)))
				Disconnect();
		}

		void Fail(const Json& id, const std::string& message)
		{
			Respond({ { "id", id }, { "ok", false }, { "error", message } });
		}

		const char8* LevelName(LogLevel level)
		{
			switch (level)
			{
				case LogLevel::Fatal:       return "fatal";
				case LogLevel::Error:       return "error";
				case LogLevel::Warning:     return "warning";
				case LogLevel::Success:     return "success";
				case LogLevel::Information: return "info";
				case LogLevel::Trace:       return "trace";
			}
			return "info";
		}

		int32 LevelRank(LogLevel level)
		{
			switch (level)
			{
				case LogLevel::Fatal:
				case LogLevel::Error:       return 3;
				case LogLevel::Warning:     return 2;
				case LogLevel::Success:
				case LogLevel::Information: return 1;
				case LogLevel::Trace:       return 0;
			}
			return 1;
		}

		int32 RankFromName(const std::string& name)
		{
			if (name == "error") return 3;
			if (name == "warning") return 2;
			if (name == "info") return 1;
			return 0;
		}

		Json Hello(const Json& id)
		{
			const Size size = Window::GetSize();
			return { { "id", id }, { "ok", true }, { "engine", kVersion }, { "frame", GetState().frame },
				{ "width", size.width }, { "height", size.height }, { "scene", SceneManager::GetActivePath() },
				{ "paused", SceneManager::IsPaused() } };
		}

		bool ApplyCodes(const Json& codes, bool down, bool keys, std::string& error)
		{
			if (!codes.is_array())
				return codes.is_null();

			State& state = GetState();
			for (const Json& value : codes)
			{
				const int32 code = value.get<int32>();
				const int32 limit = keys ? static_cast<int32>(state.input.keys.size()) : static_cast<int32>(state.input.buttons.size());
				if (code < 0 || code >= limit)
				{
					error = std::string(keys ? "Unknown key code " : "Unknown mouse button ") + std::to_string(code) + ".";
					return false;
				}
				if (keys) state.input.keys[code] = down; else state.input.buttons[code] = down;
			}
			return true;
		}

		Json ApplyInput(const Json& request)
		{
			State& state = GetState();
			const Json& id = request["id"];
			if (request.value("releaseAll", false))
				state.input = AutomationInput{};

			std::string error;
			if (!ApplyCodes(request.value("up", Json()), false, true, error)
				|| !ApplyCodes(request.value("down", Json()), true, true, error)
				|| !ApplyCodes(request.value("buttonsUp", Json()), false, false, error)
				|| !ApplyCodes(request.value("buttonsDown", Json()), true, false, error))
				return { { "id", id }, { "ok", false }, { "error", error } };

			if (request.contains("pointer"))
			{
				const Json& pointer = request["pointer"];
				if (pointer.is_array() && pointer.size() == 2)
				{
					state.input.hasPointer = true;
					state.input.pointer = Input::GetWindowPointer(Vector2(pointer[0].get<float32>(), pointer[1].get<float32>()));
				}
				else
					state.input.hasPointer = false;
			}

			return { { "id", id }, { "ok", true }, { "frame", state.frame } };
		}

		bool Contains(const std::string& text, const std::string& part)
		{
			return std::search(text.begin(), text.end(), part.begin(), part.end(),
				[](char8 a, char8 b) { return std::tolower(static_cast<unsigned char>(a)) == std::tolower(static_cast<unsigned char>(b)); }) != text.end();
		}

		// Names and live state of the entities a harness asked about. Component fields are their scene form,
		// read from the live components, so a script's current values are what comes back.
		Json Query(const Json& request)
		{
			const Json& id = request["id"];
			const Reference<Scene> scene = SceneManager::GetActiveScene();
			if (!scene)
				return { { "id", id }, { "ok", false }, { "error", "No scene is active." } };

			const std::string name = request.value("name", std::string());
			const std::string component = request.value("component", std::string());
			const bool exact = request.value("exact", false);
			const bool fields = request.value("fields", false);
			const int32 limit = std::clamp(request.value("limit", 50), 1, kMaxEntities);

			Json entities = Json::array();
			int32 matched = 0;
			for (const Reference<Entity>& entity : scene->GetEntities())
			{
				if (!name.empty() && !(exact ? entity->GetName() == name : Contains(entity->GetName(), name)))
					continue;

				const auto& components = entity->GetComponents();
				if (!component.empty() && std::none_of(components.begin(), components.end(),
					[&](const Scope<Component>& c) { return c->GetTypeName() == component; }))
					continue;

				if (++matched > limit)
					continue;

				const Vector2 position = entity->GetWorldPosition();
				const Vector2 scale = entity->GetWorldScale();
				Json item = { { "name", entity->GetName() }, { "id", entity->GetId() }, { "active", entity->IsActive() },
					{ "visible", entity->IsVisible() }, { "position", { position.x, position.y } },
					{ "rotation", entity->GetWorldRotation() }, { "scale", { scale.x, scale.y } } };
				if (const Entity* parent = entity->GetParent())
					item["parent"] = parent->GetName();

				Json types = Json::array();
				Json values = Json::object();
				for (const Scope<Component>& c : components)
				{
					types.push_back(c->GetTypeName());
					if (fields)
						values[c->GetTypeName()] = Json::parse(SceneSerializer::SerializeComponentToString(*c, {}), nullptr, false);
				}
				item["components"] = std::move(types);
				if (fields)
					item["fields"] = std::move(values);
				entities.push_back(std::move(item));
			}

			return { { "id", id }, { "ok", true }, { "frame", GetState().frame }, { "matched", matched },
				{ "entities", std::move(entities) } };
		}

		Json ReadLog(const Json& request)
		{
			const std::deque<LogEntry>& history = Log::GetHistory();
			const int64 total = static_cast<int64>(Log::GetTotalCount());
			const int64 first = total - static_cast<int64>(history.size()) + 1;
			const int64 after = request.value("after", int64(0));
			const int32 rank = RankFromName(request.value("level", std::string("info")));
			const int32 limit = std::clamp(request.value("limit", 200), 1, kMaxLogEntries);

			Json entries = Json::array();
			int64 sequence = first;
			for (const LogEntry& entry : history)
			{
				const int64 current = sequence++;
				if (current <= after || LevelRank(entry.level) < rank)
					continue;
				entries.push_back({ { "seq", current }, { "level", LevelName(entry.level) }, { "time", entry.time },
					{ "message", entry.message } });
			}

			// The newest entries matter most once the limit is reached.
			if (static_cast<int32>(entries.size()) > limit)
				entries.erase(entries.begin(), entries.end() - limit);

			return { { "id", request["id"] }, { "ok", true }, { "last", total }, { "entries", std::move(entries) } };
		}

		// A wait or capture is answered by EndFrame, and nothing more is read until it is.
		void Handle(const Json& request)
		{
			State& state = GetState();
			const Json id = request.value("id", Json());
			const std::string op = request.value("op", std::string());

			if (op == "hello")
				Respond(Hello(id));
			else if (op == "input")
				Respond(ApplyInput(request));
			else if (op == "query")
				Respond(Query(request));
			else if (op == "log")
				Respond(ReadLog(request));
			else if (op == "quit")
			{
				Respond({ { "id", id }, { "ok", true } });
				Window::RequestClose();
			}
			else if (op == "wait")
			{
				const int32 frames = std::clamp(request.value("frames", 1), 0, kMaxWaitFrames);
				const int32 milliseconds = std::clamp(request.value("ms", 0), 0, kMaxWaitMilliseconds);
				state.deferred = Deferred::Wait;
				state.deferredId = id;
				state.waitFrame = state.frame + frames;
				state.waitDeadline = SteadyClock::now() + std::chrono::milliseconds(milliseconds);
			}
			else if (op == "capture")
			{
				state.deferred = Deferred::Capture;
				state.deferredId = id;
			}
			else
				Fail(id, "Unknown operation '" + op + "'.");
		}

		bool TryConnect()
		{
			State& state = GetState();
			if (ConnectNamedPipe(state.pipe, nullptr))
				return false;

			const DWORD error = GetLastError();
			if (error == ERROR_NO_DATA)
			{
				// A client came and went before it was served.
				DisconnectNamedPipe(state.pipe);
				return false;
			}
			if (error != ERROR_PIPE_CONNECTED)
				return false;

			SetWaiting(state.pipe, true);
			state.connected = true;
			return true;
		}

		void ReadRequests()
		{
			State& state = GetState();

			DWORD available = 0;
			if (!PeekNamedPipe(state.pipe, nullptr, 0, nullptr, &available, nullptr))
			{
				Disconnect();
				return;
			}

			while (available > 0)
			{
				char8 buffer[16384];
				DWORD read = 0;
				if (!ReadFile(state.pipe, buffer, std::min<DWORD>(available, sizeof(buffer)), &read, nullptr) || read == 0)
				{
					Disconnect();
					return;
				}
				state.inbox.append(buffer, read);
				available -= read;
			}

			if (state.inbox.size() > kMaxRequestBytes)
			{
				Log::Console(LogLevel::Error, "[Automation] A request exceeded the size limit; the harness was disconnected.");
				Disconnect();
			}
		}
	}

	const AutomationInput* Automation::GetInjectedInput()
	{
		State& state = GetState();
		if (Application::IsEditor())
			return nullptr;

		if (!state.requested)
		{
			const std::optional<std::wstring> name = ReadPipeName();
			if (!name)
				return nullptr;
			state.pipeName = *name;
			state.requested = true;
		}

		return &state.input;
	}

	bool Automation::IsActive()
	{
		return GetState().pipe != INVALID_HANDLE_VALUE;
	}

	void Automation::Start()
	{
		State& state = GetState();
		if (!state.requested || state.pipe != INVALID_HANDLE_VALUE)
			return;

		PSECURITY_DESCRIPTOR descriptor = nullptr;
		if (!MakeOwnerOnlyDescriptor(descriptor))
		{
			Log::Console(LogLevel::Error, "[Automation] Could not secure the automation pipe; automation is off.");
			return;
		}

		SECURITY_ATTRIBUTES attributes{ sizeof(SECURITY_ATTRIBUTES), descriptor, FALSE };
		// The first instance only, so a pipe squatting on the name makes this fail instead of sharing it.
		state.pipe = CreateNamedPipeW(state.pipeName.c_str(), PIPE_ACCESS_DUPLEX | FILE_FLAG_FIRST_PIPE_INSTANCE,
			PIPE_TYPE_BYTE | PIPE_READMODE_BYTE | PIPE_NOWAIT | PIPE_REJECT_REMOTE_CLIENTS, 1, 1 << 16, 1 << 16, 0, &attributes);
		LocalFree(descriptor);

		if (state.pipe == INVALID_HANDLE_VALUE)
			Log::Console(LogLevel::Error, "[Automation] Could not open the automation pipe; automation is off.");
		else
			Log::Console(LogLevel::Information, "[Automation] Waiting for a harness.");
	}

	void Automation::Stop()
	{
		State& state = GetState();
		if (state.pipe == INVALID_HANDLE_VALUE)
			return;

		if (state.connected)
			Disconnect();
		CloseHandle(state.pipe);
		state.pipe = INVALID_HANDLE_VALUE;
	}

	void Automation::BeginFrame()
	{
		State& state = GetState();
		if (state.pipe == INVALID_HANDLE_VALUE || (!state.connected && !TryConnect()))
			return;

		ReadRequests();

		while (state.connected && state.deferred == Deferred::None)
		{
			const size_t end = state.inbox.find('\n');
			if (end == std::string::npos)
				break;

			const std::string line = state.inbox.substr(0, end);
			state.inbox.erase(0, end + 1);

			const Json request = Json::parse(line, nullptr, false);
			if (!request.is_object())
			{
				Fail(Json(), "A request must be one JSON object per line.");
				continue;
			}

			try
			{
				Handle(request);
			}
			catch (const std::exception& exception)
			{
				state.deferred = Deferred::None;
				Fail(request.value("id", Json()), exception.what());
			}
		}
	}

	void Automation::EndFrame()
	{
		State& state = GetState();
		if (!state.connected)
			return;

		++state.frame;

		if (state.deferred == Deferred::Capture)
		{
			state.deferred = Deferred::None;
			const Size size = Window::GetSize();
			const uint32 width = static_cast<uint32>(size.width);
			const uint32 height = static_cast<uint32>(size.height);
			if (width == 0 || height == 0)
			{
				Fail(state.deferredId, "The window has no area to capture.");
				return;
			}

			std::vector<uint8> pixels;
			RenderCommand::ReadFrame(width, height, pixels);
			Respond({ { "id", state.deferredId }, { "ok", true }, { "frame", state.frame }, { "width", width },
				{ "height", height }, { "format", "rgb-bottom-up" }, { "bytes", pixels.size() } },
				pixels.data(), pixels.size());
		}
		else if (state.deferred == Deferred::Wait && state.frame >= state.waitFrame && SteadyClock::now() >= state.waitDeadline)
		{
			state.deferred = Deferred::None;
			Respond({ { "id", state.deferredId }, { "ok", true }, { "frame", state.frame } });
		}
	}
}

#else

namespace Lion
{
	const AutomationInput* Automation::GetInjectedInput() { return nullptr; }
	bool Automation::IsActive() { return false; }
	void Automation::Start() {}
	void Automation::Stop() {}
	void Automation::BeginFrame() {}
	void Automation::EndFrame() {}
}

#endif
