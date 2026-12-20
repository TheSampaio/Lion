#include <Lion/Lion.h>
#include <Lion/Scripting/CSharpRuntime.h>
#include <Lion/Scripting/CSharpScript.h>
#include <Lion/Logic/ComponentRegistry.h>
#include <Lion/Logic/Reflector.h>
#include <Lion/Core/Filesystem.h>
#include <Lion/Core/Vault.h>
#include <Lion/Core/DynamicLibrary.h>
#include <Lion/Core/GameModule.h>

#include <chrono>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <stdexcept>
#include <thread>

using namespace Lion;

namespace
{
	class AuthoringEdit final : public Reflector
	{
	public:
		void Field(const char8* name, float32& value) override { if (std::string(name) == "_speed") value = 62.5f; }
		void Field(const char8* name, int32& value) override { if (std::string(name) == "_count") value = 7; }
		void Field(const char8*, bool& value) override { value = false; }
		void Field(const char8*, std::string& value) override { value = "Edited café"; }
		void Field(const char8*, Vector& value) override { value = Vector(5, 6, 0); }
		void FieldAsset(const char8*, std::string&) override {}
	};

	class NestedEdit final : public Reflector
	{
	public:
		explicit NestedEdit(Component& target) : mTarget(target) {}
		void Field(const char8*, float32& value) override
		{
			mTarget.Reflect(mEdit);
			value = 91;
		}
		void Field(const char8*, int32&) override {}
		void Field(const char8*, bool&) override {}
		void Field(const char8*, std::string&) override {}
		void Field(const char8*, Vector&) override {}
		void FieldAsset(const char8*, std::string&) override {}
	private:
		Component& mTarget;
		AuthoringEdit mEdit;
	};

	class ChoiceEdit final : public Reflector
	{
	public:
		explicit ChoiceEdit(std::string replacement) : mReplacement(std::move(replacement)) {}
		void Field(const char8*, float32&) override {}
		void Field(const char8*, int32&) override {}
		void Field(const char8*, bool&) override {}
		void Field(const char8*, std::string&) override {}
		void Field(const char8*, Vector&) override {}
		void FieldAsset(const char8*, std::string&) override {}
		void FieldChoice(const char8*, std::string& value, const std::vector<std::string>& choices) override
		{
			options = choices;
			seen = value;
			value = mReplacement;
		}
		std::vector<std::string> options;
		std::string seen;
	private:
		std::string mReplacement;
	};

	// Sets LinkProbe's links and lists the way the Inspector would, by name.
	class LinkEdit final : public Reflector
	{
	public:
		LinkEdit(Reference<Entity> target, Reference<Entity> helper) : mTarget(std::move(target)), mHelper(std::move(helper)) {}
		void Field(const char8* name, float32&) override {}
		void Field(const char8* name, int32& value) override
		{
			const std::string field(name);
			if (field.starts_with("Numbers[")) value = 5 + (field[8] - '0');
		}
		void Field(const char8*, bool&) override {}
		void Field(const char8*, std::string&) override {}
		void Field(const char8*, Vector&) override {}
		void FieldAsset(const char8*, std::string&) override {}
		void FieldVector2(const char8* name, float32& x, float32& y) override { if (std::string(name) == "Points[0]") { x = 1; y = 2; } }
		void FieldChoice(const char8* name, std::string& value, const std::vector<std::string>&) override
		{
			value = std::string(name) == "Modes[0]" ? "Reverse" : "Fast";
		}
		void FieldEntity(const char8* name, EntityReference& value, const std::string& component) override
		{
			const std::string field(name);
			requirements[field] = component;
			value.target = field == "Helper" || field == "Group[1]" ? mHelper : mTarget;
		}
		bool BeginList(const char8* name, int32& count) override
		{
			const std::string field(name);
			count = field == "Numbers" ? 3 : field == "Points" ? 1 : 2;
			return true;
		}
		std::unordered_map<std::string, std::string> requirements;
	private:
		Reference<Entity> mTarget, mHelper;
	};

	// Writes, or reads back, one integer field by name.
	class IntField final : public Reflector
	{
	public:
		IntField(std::string name, std::optional<int32> write = std::nullopt) : mName(std::move(name)), mWrite(write) {}
		void Field(const char8*, float32&) override {}
		void Field(const char8* name, int32& value) override
		{
			if (mName != name) return;
			if (mWrite) value = *mWrite;
			read = value;
		}
		void Field(const char8*, bool&) override {}
		void Field(const char8*, std::string&) override {}
		void Field(const char8*, Vector&) override {}
		void FieldAsset(const char8*, std::string&) override {}
		std::optional<int32> read;
	private:
		std::string mName;
		std::optional<int32> mWrite;
	};

	// Reads back where the links of a loaded LinkProbe point.
	class LinkRead final : public Reflector
	{
	public:
		void Field(const char8*, float32&) override {}
		void Field(const char8*, int32&) override {}
		void Field(const char8*, bool&) override {}
		void Field(const char8*, std::string&) override {}
		void Field(const char8*, Vector&) override {}
		void FieldAsset(const char8*, std::string&) override {}
		void FieldEntity(const char8* name, EntityReference& value, const std::string&) override { targets[name] = value.target.lock().get(); }
		std::unordered_map<std::string, Entity*> targets;
	};

	void Require(bool condition, const std::string& message)
	{
		if (!condition)
			throw std::runtime_error(message);
	}

	Reference<Entity> AddScript(const Reference<Scene>& scene, const std::string& type,
		const std::string& name = "Managed Entity")
	{
		Reference<Entity> entity = MakeReference<Entity>();
		entity->SetName(name);
		entity->AddComponent<CSharpScript>(type);
		scene->Add(entity);
		return entity;
	}

	class NativeMover final : public Component
	{
	public:
		void OnUpdate() override
		{
			const Reference<Transform> transform = GetTransform();
			Vector2 position = transform->GetPosition();
			position.x += GetOwner().GetScene()->GetDeltaTime();
			transform->SetPosition(position);
		}
	};

	double Measure(const Reference<Scene>& scene)
	{
		const auto started = std::chrono::steady_clock::now();
		for (int32 frame = 0; frame < 1000; ++frame)
			scene->OnUpdate(0.001f);

		return std::chrono::duration<double, std::milli>(std::chrono::steady_clock::now() - started).count();
	}
}

int main(int argc, const char* argv[])
{
	try
	{
		Require(argc == 7, "usage: CSharpIntegration <runtime-dir> <hostfxr> <examples-dll> <tests-dll> <invalid-dll> <game-module>");
		std::string error;
		Require(!CSharpRuntime::Initialize("missing", argv[2], error), "Missing runtime must fail cleanly.");
		Require(CSharpRuntime::Initialize(argv[1], argv[2], error), error);
		Require(!CSharpRuntime::Initialize(argv[1], argv[2], error), "Duplicate initialization must be rejected.");
		Require(ComponentRegistry::RegisterNamed("Lion.Scripting.Examples.Mover", []() -> Scope<Component> { return MakeScope<NativeMover>(); }), "Collision fixture registration failed.");
		Require(!CSharpRuntime::LoadAssembly(argv[3], error), "Managed discovery replaced a native component.");
		ComponentRegistry::UnregisterNamed("Lion.Scripting.Examples.Mover");
		Require(CSharpRuntime::LoadAssembly(argv[3], error), error);
		Require(CSharpRuntime::LoadAssembly(argv[4], error), error);
		Require(!CSharpRuntime::LoadAssembly(argv[5], error) && error.find("Editable field") != std::string::npos,
			"Unsupported editable fields must fail discovery with a diagnostic.");
		Require(!ComponentRegistry::Contains("Lion.Scripting.Invalid.ValidBeforeFailure"), "Failed discovery partially registered types.");
		Require(!CSharpRuntime::LoadAssembly(argv[4], error), "Duplicate type registration must be rejected.");

		bool wrongThreadRejected = false;
		std::thread worker([&] { std::string reason; wrongThreadRejected = !CSharpRuntime::LoadAssembly(argv[4], reason); });
		worker.join();
		Require(wrongThreadRejected, "Native hosting calls must reject worker threads.");

		Reference<Scene> bindingScene = MakeReference<Scene>();
		// Probe comes first: authored Awake must still be able to resolve later entities.
		Require(SceneSerializer::DeserializeFromString(bindingScene, R"({"entities":[
			{"name":"Binding Probe","components":[{"type":"Lion.Scripting.Tests.BindingsProbe"}]},
			{"name":"Caption","components":[{"type":"TextRenderer"},{"type":"SpriteRenderer"}]}]})"),
			"Could not deserialize the authored binding scene.");
		Reference<Entity> bindingProbe = bindingScene->FindEntity("Binding Probe");
		Reference<Entity> caption = bindingScene->FindEntity("Caption café");
		Require(caption != nullptr, "Authored Awake ran before the complete scene was attached.");
		bindingScene->OnUpdate(0.01f);
		bindingScene->OnUpdate(0.01f);
		Require(bindingProbe->GetTransform()->GetPosition().x == 2, CSharpRuntime::GetLastError());
		Require(caption->GetComponent<TextRenderer>()->GetText() == "C# café ✓", "Typed text binding lost UTF-8.");
		caption->RemoveComponent<SpriteRenderer>();
		bindingScene->OnUpdate(0.01f);
		Require(bindingProbe->GetTransform()->GetPosition().x == 3, CSharpRuntime::GetLastError());
		bindingScene->Clear();
		Reference<Entity> bindingObserver = AddScript(bindingScene, "Lion.Scripting.Tests.BindingLifetimeObserver");
		Require(bindingObserver->GetTransform()->GetPosition().x == 78, CSharpRuntime::GetLastError());
		bindingScene->Clear();

		Require(CSharpRuntime::SetGameplayActive(false), "Could not enter authoring mode.");
		Reference<Scene> authored = MakeReference<Scene>();
		Reference<Entity> authoredOwner = MakeReference<Entity>();
		Component* authoredScript = authoredOwner->AddComponentByName("Lion.Scripting.Tests.AuthoringProbe");
		Require(authoredScript != nullptr && authoredScript->GetTypeName() == "Lion.Scripting.Tests.AuthoringProbe", "Script identity was not registered.");
		authoredOwner->AddComponentByName("Lion.Scripting.Examples.Mover");
		authored->Add(authoredOwner);
		authored->OnUpdate(0.5f);
		Require(authoredOwner->GetTransform()->GetPosition() == Vector2(0), "C# gameplay ran during authoring.");
		const std::string defaults = SceneSerializer::SerializeToString(authored);
		Require(defaults.find("_speed") != std::string::npos && defaults.find("12.0") != std::string::npos
			&& defaults.find("Offset.x") != std::string::npos && defaults.find("Offset.z") == std::string::npos,
			"Editable defaults or 2D serialization metadata were lost.");
		AuthoringEdit edit;
		authoredScript->Reflect(edit);
		const std::string snapshot = SceneSerializer::SerializeToString(authored);
		Require(snapshot.find("62.5") != std::string::npos && snapshot.find("Lion.Scripting.Examples.Mover") != std::string::npos,
			"Editing fields or saving two adapter identities failed.");
		Require(SceneSerializer::DeserializeFromString(authored, snapshot), "Authoring round trip failed.");
		Require(CSharpRuntime::SetGameplayActive(true), "Could not enter runtime mode.");
		Require(SceneSerializer::DeserializeFromString(authored, snapshot), "Play reconstruction failed.");
		const Reference<Entity> playedOwner = authored->GetEntities().front();
		Require(playedOwner->GetTransform()->GetPosition().x == 62.5f
			&& playedOwner->GetTransform()->GetRotation() == 7
			&& playedOwner->GetTransform()->GetScale() == Vector2(5, 6), "Authored fields were not applied before Awake.");
		authored->OnUpdate(0.5f);
		Require(playedOwner->GetTransform()->GetPosition().x == 112.5f, "Boolean field or multiple-script updates failed.");
		NestedEdit nested(*playedOwner->GetComponents().front());
		playedOwner->GetComponents().front()->Reflect(nested);
		authored->OnUpdate(0.5f);
		Require(playedOwner->GetTransform()->GetPosition().x == 141, "Reentrant Inspector reflection invalidated field storage or lost an edit.");
		authored->Clear();
		CSharpRuntime::SetGameplayActive(false);
		Require(SceneSerializer::DeserializeFromString(authored, snapshot), "Stop reconstruction failed.");
		Require(authored->GetEntities().front()->GetTransform()->GetPosition() == Vector2(0), "Stop ran managed Awake instead of restoring authoring.");
		authored->Clear();
		std::string incompatible = snapshot;
		const std::string savedField = "\"_speed\": 62.5";
		const auto fieldPosition = incompatible.find(savedField);
		Require(fieldPosition != std::string::npos, "Missing saved field fixture.");
		incompatible.replace(fieldPosition, savedField.size(), "\"_speed\": \"invalid\"");
		Require(SceneSerializer::DeserializeFromString(authored, incompatible), "Incompatible managed fields crashed scene reconstruction.");
		CSharpRuntime::SetGameplayActive(true);
		const std::string recovered = SceneSerializer::SerializeToString(authored);
		Require(SceneSerializer::DeserializeFromString(authored, recovered), "Recovered defaults did not load.");
		Require(authored->GetEntities().front()->GetTransform()->GetPosition().x == 12,
			"Incompatible field data did not restore managed defaults.");
		authored->Clear();
		CSharpRuntime::SetGameplayActive(true);

		// Enum fields are saved by option name and offered to the Inspector as a choice.
		CSharpRuntime::SetGameplayActive(false);
		Reference<Scene> choices = MakeReference<Scene>();
		Reference<Entity> chooser = MakeReference<Entity>();
		chooser->AddComponentByName("Lion.Scripting.Tests.ChoiceProbe");
		choices->Add(chooser);
		ChoiceEdit choice("Reverse");
		chooser->GetComponents().front()->Reflect(choice);
		Require(choice.options == std::vector<std::string>{ "Slow", "Fast", "Reverse" } && choice.seen == "Fast",
			"Enum options or default were not described.");
		const std::string chosen = SceneSerializer::SerializeToString(choices);
		Require(chosen.find("\"Mode\": \"Reverse\"") != std::string::npos, "Enum field was not saved by name: " + chosen);
		CSharpRuntime::SetGameplayActive(true);
		Require(SceneSerializer::DeserializeFromString(choices, chosen), "Enum scene reconstruction failed.");
		Require(choices->GetEntities().front()->GetTransform()->GetScale() == Vector2(3), "Saved enum name was not applied before Awake.");
		std::string renamed = chosen;
		renamed.replace(renamed.find("\"Reverse\""), 9, "\"Missing\"");
		Require(SceneSerializer::DeserializeFromString(choices, renamed), "Unknown enum name crashed reconstruction.");
		Require(choices->GetEntities().front()->GetTransform()->GetScale() == Vector2(2),
			"An unknown saved enum name did not fall back to the default.");
		choices->Clear();

		// Links and lists authored in the editor survive the scene file and reach the managed instance by Awake.
		CSharpRuntime::SetGameplayActive(false);
		{
			Reference<Scene> authoredLinks = MakeReference<Scene>();
			Reference<Entity> target = MakeReference<Entity>();
			target->SetName("Link Target");
			target->AddComponent<SpriteRenderer>();
			Reference<Entity> helper = MakeReference<Entity>();
			helper->SetName("Link Helper");
			helper->AddComponentByName("Lion.Scripting.Tests.LinkTarget");
			Reference<Entity> linker = MakeReference<Entity>();
			linker->SetName("Linker");
			linker->AddComponentByName("Lion.Scripting.Tests.LinkProbe");
			authoredLinks->AddBatch({ target, helper, linker });
			LinkEdit edit(target, helper);
			linker->GetComponents().front()->Reflect(edit);
			Require(edit.requirements["Target"].empty() && edit.requirements["Helper"] == "Lion.Scripting.Tests.LinkTarget"
				&& edit.requirements["Sprite"] == "SpriteRenderer" && edit.requirements["Group[0]"].empty(),
				"Links did not name the component they require.");
			const std::string linked = SceneSerializer::SerializeToString(authoredLinks);
			Require(linked.find("\"Numbers.count\": 3") != std::string::npos && linked.find("\"Helper\": 1") != std::string::npos,
				"Links or lists were not saved by place: " + linked);
			authoredLinks->Clear();
			CSharpRuntime::SetGameplayActive(true);
			Reference<Scene> loadedLinks = MakeReference<Scene>();
			Require(SceneSerializer::DeserializeFromString(loadedLinks, linked), "Linked scene did not load.");
			const auto& loaded = loadedLinks->GetEntities();
			const Reference<Entity> loadedLinker = loaded.back();
			Require(loadedLinker->GetTransform()->GetScale() == Vector2(127), "Links or lists did not reach Awake (bits "
				+ std::to_string(loadedLinker->GetTransform()->GetScale().x) + "): " + CSharpRuntime::GetLastError());
			LinkRead read;
			loadedLinker->GetComponents().front()->Reflect(read);
			Require(read.targets["Target"] == loaded.front().get() && read.targets["Group[1]"] == std::next(loaded.begin())->get(),
				"Loaded links do not point at the loaded entities.");
			// A link never keeps its target alive, and a destroyed one reads as none.
			loaded.front()->RemoveFromScene();
			loadedLinks->OnUpdate(0.0f);
			LinkRead after;
			loadedLinker->GetComponents().front()->Reflect(after);
			Require(after.targets["Target"] == nullptr, "A destroyed link target was still named.");
			loadedLinks->Clear();
		}

		// A game module rebuilt during play swaps only its own components; the running scene keeps the rest.
		{
			DynamicLibrary module;
			Require(LoadGameModule(module, argv[6]), "The Sandbox game module did not load.");
			Reference<Scene> running = MakeReference<Scene>();
			Reference<Entity> brick = MakeReference<Entity>();
			brick->SetName("Reload Brick");
			RigidBody2D* body = brick->AddComponent<RigidBody2D>(BodyType::Static);
			brick->AddComponent<BoxCollider2D>(20.0f, 10.0f);
			Component* native = brick->AddComponentByName("Brick");
			Require(native != nullptr, "The game module did not register Brick.");
			IntField hitPoints("Hit Points", 4);
			native->Reflect(hitPoints);
			brick->AddComponent<CSharpScript>("Lion.Scripting.Tests.AwakeCounter");
			running->Add(brick);
			for (int32 index = 0; index < 3; index++) running->OnUpdate(1.0f / 60.0f);
			const uint64 instance = brick->GetComponent<CSharpScript>()->GetInstance();
			const b2BodyId bodyId = body->GetBodyId();

			DetachedComponents detached = DetachModuleComponents(*running);
			Require(detached.GetCount() == 1 && brick->GetComponents().size() == 3, "Detaching took more than the module's components.");
			UnloadGameModule(module);
			Require(LoadGameModule(module, argv[6]), "The rebuilt game module did not load.");
			Require(ReattachModuleComponents(detached) == 0, "A module component was not recreated.");

			const auto& components = brick->GetComponents();
			IntField restored("Hit Points");
			components[2]->Reflect(restored);
			Require(components.size() == 4 && components[2]->GetTypeName() == "Brick" && restored.read == 4,
				"The recreated component lost its place or its fields.");
			Require(brick->GetComponent<RigidBody2D>() == body && B2_ID_EQUALS(body->GetBodyId(), bodyId)
				&& brick->GetComponent<CSharpScript>()->GetInstance() == instance && running->GetEntities().size() == 1,
				"Reloading the module disturbed the rest of the running scene.");
			running->OnUpdate(1.0f / 60.0f);
			Require(brick->GetTransform()->GetScale() == Vector2(1, 4), "The scene's other scripts woke again or stopped updating.");
			// Nothing may hold an entity, and so a module component, past the module it came from.
			running->Clear();
			brick.reset();
			UnloadGameModule(module);
		}

		Reference<Scene> scene = MakeReference<Scene>();
		const auto renderScene = MakeReference<Scene>();
		const auto renderProbe = AddScript(renderScene, "Lion.Scripting.Tests.RenderProbe");
		renderScene->OnRender();
		Require(renderProbe->GetTransform()->GetPosition().x == 1, "Managed native render callback did not run.");
		renderProbe->SetVisible(false);
		renderScene->OnRender();
		Require(renderProbe->GetTransform()->GetPosition().x == 1, "Hidden owner received managed rendering.");
		renderScene->Clear();
		const auto resourceFixture = std::filesystem::absolute(argv[0]).parent_path() / "Resources";
		std::filesystem::create_directories(resourceFixture);
		const std::string resourceText = "Resource caf\xC3\xA9 \xE2\x9C\x93\n";
		std::ofstream(resourceFixture / "Plain.txt", std::ios::binary) << resourceText;
		std::ofstream(resourceFixture / "Sealed.txt", std::ios::binary) << Vault::Seal(resourceText);
		std::ofstream(resourceFixture / "Empty.txt", std::ios::binary);
		SetResourceOverrideDirectory(resourceFixture.string());
		const auto gameplayScene = MakeReference<Scene>();
		const auto gameplay = AddScript(gameplayScene, "Lion.Scripting.Tests.GameplayProbe");
		Require(gameplay->GetTransform()->GetScale().y == 91, "Gameplay API setup failed: " + CSharpRuntime::GetLastError());
		for (int32 index = 0; index < 1000; index++) gameplayScene->OnUpdate(0.016f);
		Require(gameplay->GetTransform()->GetScale() == Vector2(1000, 92), "Gameplay physics/lifetime contract failed: " + CSharpRuntime::GetLastError());
		gameplayScene->OnUpdate(0.016f, true);
		Require(gameplay->GetTransform()->GetScale().x == 1001, "Paused managed updates did not opt in.");
		gameplayScene->Clear();
		std::filesystem::create_directories(resourceFixture / "Config");
		std::ofstream(resourceFixture / "Config" / "Input.lninput", std::ios::binary) << Vault::Seal(
			R"({"actions":[{"name":"Probe Fire","deadzone":0.1,"bindings":[{"device":"mouse_button","code":0}]}]})");
		const auto inputScene = MakeReference<Scene>();
		const auto inputProbe = AddScript(inputScene, "Lion.Scripting.Tests.InputBindingProbe");
		Require(inputProbe->GetTransform()->GetScale() == Vector2(5), "Input rebinding failed: " + CSharpRuntime::GetLastError());
		inputScene->Clear();
		SetResourceOverrideDirectory("");
		const auto contactScene = MakeReference<Scene>();
		const auto contact = AddScript(contactScene, "Lion.Scripting.Tests.ContactProbe");
		for (int32 index = 0; index < 130; index++) contactScene->OnUpdate(1.0f / 60.0f);
		const Vector2 contacts = contact->GetTransform()->GetScale();
		Require(contacts.x == 11, "Trigger enter/exit were not reported once each (enter+exit*10 = " + std::to_string(contacts.x) + ").");
		Require(contacts.y == 11, "Collision begin/end were not reported once each (begin+end*10 = " + std::to_string(contacts.y) + ").");
		contactScene->Clear();
		const auto releaseScene = MakeReference<Scene>();
		const auto release = AddScript(releaseScene, "Lion.Scripting.Tests.ReleaseProbe");
		for (int32 index = 0; index < 60; index++) releaseScene->OnUpdate(1.0f / 60.0f);
		Require(release->GetTransform()->GetScale() == Vector2(60), "Destruction endings failed: " + CSharpRuntime::GetLastError());
		releaseScene->Clear();
		const auto layerScene = MakeReference<Scene>();
		const auto layered = AddScript(layerScene, "Lion.Scripting.Tests.LayerProbe");
		for (int32 index = 0; index < 90; index++) layerScene->OnUpdate(1.0f / 60.0f);
		Require(layered->GetTransform()->GetScale() == Vector2(9), "Layers, filters or casts failed: " + CSharpRuntime::GetLastError());
		layerScene->Clear();
		{
			const auto saved = MakeReference<Scene>();
			const auto entity = MakeReference<Entity>();
			entity->AddComponent<RigidBody2D>(BodyType::Static);
			auto* collider = entity->AddComponent<CircleCollider2D>(4.0f);
			collider->SetLayer(3);
			collider->SetCollidesWith(0x80000005u);
			saved->Add(entity);
			const std::string text = SceneSerializer::SerializeToString(saved);
			const auto loaded = MakeReference<Scene>();
			Require(SceneSerializer::DeserializeFromString(loaded, text), "Layered collider scene did not load.");
			const auto* restored = loaded->GetEntities().front()->GetComponent<CircleCollider2D>();
			Require(restored && restored->GetLayer() == 3 && restored->GetCollidesWith() == 0x80000005u,
				"Collider layer or mask did not survive serialization: " + text);
			saved->Clear();
			loaded->Clear();
		}
		const auto forceScene = MakeReference<Scene>();
		const auto force = AddScript(forceScene, "Lion.Scripting.Tests.ForceProbe");
		Require(force->GetComponent<RigidBody2D>() != nullptr, "Force probe setup failed: " + CSharpRuntime::GetLastError());
		for (int32 index = 0; index < 90; index++) forceScene->OnUpdate(1.0f / 60.0f);
		const Vector2 velocity = force->GetTransform()->GetScale();
		Require(std::abs(velocity.x - 50) < 0.5f && std::abs(velocity.y - 600) < 15,
			"Force/impulse response was wrong: (" + std::to_string(velocity.x) + ", " + std::to_string(velocity.y) + ").");
		forceScene->Clear();
		const auto overlapScene = MakeReference<Scene>();
		const auto overlap = AddScript(overlapScene, "Lion.Scripting.Tests.OverlapProbe");
		Require(overlap->GetTransform()->GetScale() == Vector2(7), "Overlap queries failed: " + CSharpRuntime::GetLastError());
		overlapScene->Clear();
		Require(CSharpRuntime::GetLastError().find("visitor received") == std::string::npos, "A trigger visitor heard trigger events.");
		Reference<Entity> probe = AddScript(scene, "Lion.Scripting.Tests.LifecycleProbe");
		Require(probe->GetTransform()->GetPosition() == Vector2(1, 2), CSharpRuntime::GetLastError());
		scene->OnUpdate(0.25f);
		Require(probe->GetTransform()->GetPosition() == Vector2(26, 2), "Managed update did not modify native Transform.");
		Require(probe->GetTransform()->GetRotation() == 4 && probe->GetTransform()->GetScale() == Vector2(2),
			"Update pass order or Transform round trip failed.");
		probe->SetEnabled(false);
		scene->OnUpdate(0.25f);
		Require(probe->GetTransform()->GetPosition() == Vector2(26, 2)
			&& probe->GetTransform()->GetRotation() == 10, "Disabled owner received updates.");
		probe->SetEnabled(true);
		Require(probe->GetTransform()->GetRotation() == 20, "Enable callback did not run.");
		probe->GetComponent<CSharpScript>()->SetEnabled(false);
		scene->OnUpdate(0.25f);
		Require(probe->GetTransform()->GetPosition() == Vector2(26, 2), "Disabled script received updates.");
		probe->GetComponent<CSharpScript>()->SetEnabled(true);
		scene->OnUpdate(0.25f, true);
		Require(probe->GetTransform()->GetPosition() == Vector2(26, 2), "Paused scene received gameplay updates.");
		probe->SetVisible(false);
		scene->OnUpdate(0.25f);
		Require(probe->GetTransform()->GetPosition() == Vector2(51, 2), "Hidden entity stopped updating.");

		Reference<Entity> fault = AddScript(scene, "Lion.Scripting.Tests.FaultProbe", "Fault Entity");
		scene->OnUpdate(0.01f);
		const std::string failure = CSharpRuntime::GetLastError();
		Require(failure.find("Intentional script failure") != std::string::npos
			&& failure.find("Fault Entity") != std::string::npos && failure.find("OnUpdate") != std::string::npos
			&& failure.find("FaultProbe") != std::string::npos, "Script failure context was lost.");
		scene->OnUpdate(0.01f);
		Require(fault->GetTransform()->GetPosition() == Vector2(1), "Faulted script kept receiving updates.");
		scene->Remove(fault);
		scene->FlushRemovals();
		Require(fault->GetTransform()->GetRotation() == 99, "Faulted script did not run cleanup.");

		Reference<Entity> victim = AddScript(scene, "Lion.Scripting.Tests.LifetimeVictim");
		scene->Remove(victim);
		scene->FlushRemovals();
		Reference<Entity> observer = AddScript(scene, "Lion.Scripting.Tests.LifetimeObserver");
		Require(observer->GetTransform()->GetRotation() == 77, "Retained native entity kept a stale managed handle valid.");
		scene->Add(victim);
		Reference<Entity> observerAfterReadd = AddScript(scene, "Lion.Scripting.Tests.LifetimeObserver");
		Require(observerAfterReadd->GetTransform()->GetRotation() == 77, "Re-adding the native owner revived an old token.");
		AddScript(scene, "Lion.Scripting.Tests.ConstructorFault");
		Require(CSharpRuntime::GetLastError().find("Intentional constructor failure") != std::string::npos,
			"Constructor exception crossed or disappeared at the native boundary.");
		scene->Clear();
		Require(probe->GetTransform()->GetRotation() == 99, "Scene clear missed managed cleanup.");
		Require(CSharpRuntime::Shutdown(error), error);
		Require(!ComponentRegistry::Contains("Lion.Scripting.Tests.AuthoringProbe"), "Shutdown retained managed registry factories.");

		Require(CSharpRuntime::Initialize(argv[1], argv[2], error), error);
		Require(CSharpRuntime::LoadAssembly(argv[3], error), error);
		Require(CSharpRuntime::LoadAssembly(argv[4], error), error);
		Reference<Scene> reloaded = MakeReference<Scene>();
		Reference<Entity> reclamation = AddScript(reloaded, "Lion.Scripting.Tests.ReclamationProbe");
		// Examples and tests unloaded at shutdown, plus the conflicting and invalid discovery attempts.
		const Vector2 contexts = reclamation->GetTransform()->GetScale();
		Require(contexts.y >= 4 && contexts.x == 0, "Unloaded game contexts were not reclaimed: "
			+ std::to_string(contexts.x) + " of " + std::to_string(contexts.y) + " still alive.");
		Reference<Entity> staleAcrossRestart = AddScript(reloaded, "Lion.Scripting.Tests.LifetimeObserver");
		Require(staleAcrossRestart->GetTransform()->GetRotation() == 77, "Runtime restart revived an invalid Entity.");
		// In-place reload keeps the native scene and carries managed state into the new build's instances.
		const auto reloadCopy = std::filesystem::absolute(argv[0]).parent_path() / "ReloadedTests";
		std::filesystem::remove_all(reloadCopy);
		std::filesystem::copy(std::filesystem::path(argv[4]).parent_path(), reloadCopy, std::filesystem::copy_options::recursive);
		const std::string reloadedTests = (reloadCopy / std::filesystem::path(argv[4]).filename()).string();
		Reference<Scene> hot = MakeReference<Scene>();
		Reference<Entity> hotProbe = AddScript(hot, "Lion.Scripting.Tests.HotReloadProbe");
		for (int32 index = 0; index < 3; index++) hot->OnUpdate(0.01f);
		Require(hotProbe->GetTransform()->GetScale() == Vector2(3, 2047), "Hot reload fixture did not start: " + CSharpRuntime::GetLastError());
		Require(!CSharpRuntime::ReloadAssembly(argv[4], argv[5], error) && hotProbe->GetComponent<CSharpScript>()->GetInstance() != 0,
			"An invalid build replaced the running assembly.");
		hot->OnUpdate(0.01f);
		Require(hotProbe->GetTransform()->GetScale() == Vector2(4, 2047), "A failed reload disturbed running gameplay.");
		Require(CSharpRuntime::ReloadAssembly(argv[4], reloadedTests, error), error);
		for (int32 index = 0; index < 2; index++) hot->OnUpdate(0.01f);
		Require(hotProbe->GetTransform()->GetScale() == Vector2(6, 2047), "Reload lost carried state (expected 2047, got "
			+ std::to_string(hotProbe->GetTransform()->GetScale().y) + "): " + CSharpRuntime::GetLastError());
		Require(hot->GetEntities().size() == 2, "Reload reconstructed the scene or re-ran Awake.");
		Reference<Entity> afterReload = AddScript(hot, "Lion.Scripting.Tests.ReclamationProbe");
		Require(afterReload->GetTransform()->GetScale().x == 0, "The retired build's context was not reclaimed after reload.");
		hot->Clear();
		Reference<Entity> mover = AddScript(reloaded, "Lion.Scripting.Examples.Mover");
		reloaded->OnUpdate(0.5f);
		Require(mover->GetTransform()->GetPosition() == Vector2(50, 0), "The real example failed after runtime restart.");
		reloaded->Clear();

		Reference<Scene> managedBenchmark = MakeReference<Scene>();
		Reference<Scene> nativeBenchmark = MakeReference<Scene>();
		for (int32 index = 0; index < 256; ++index)
		{
			AddScript(managedBenchmark, "Lion.Scripting.Tests.AllocationProbe");
			Reference<Entity> native = MakeReference<Entity>();
			native->AddComponent<NativeMover>();
			nativeBenchmark->Add(native);
		}
		const double nativeMilliseconds = Measure(nativeBenchmark);
		const double managedMilliseconds = Measure(managedBenchmark);
		Require(CSharpRuntime::GetLastError().empty(), CSharpRuntime::GetLastError());
		std::cout << "256 entities x 1000 scene updates: native=" << nativeMilliseconds
			<< " ms; hosted C#=" << managedMilliseconds << " ms; no managed allocations after warmup.\n";
		managedBenchmark->Clear();
		nativeBenchmark->Clear();
		Require(CSharpRuntime::Shutdown(error), error);
		std::cout << "C# native integration checks passed.\n";
		return 0;
	}
	catch (const std::exception& exception)
	{
		std::cerr << exception.what() << '\n';
		return 1;
	}
}
