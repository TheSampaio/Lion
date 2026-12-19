#include "Engine.h"
#include "CSharpScript.h"

#include <Lion/Logic/Entity.h>
#include <Lion/Logic/Scene.h>
#include <Lion/Logic/Reflector.h>
#include <Lion/Core/Log.h>
#include <Lion/Math/Vector.h>
#include <Lion/Scripting/CSharpRuntime.h>

namespace Lion
{
	CSharpScript::CSharpScript(const std::string& typeName) : mScriptTypeName(typeName)
	{
		CSharpRuntime::GetFields(typeName, mFields);
	}
	CSharpScript::~CSharpScript() { OnDestroy(); }

	void CSharpScript::OnAwake()
	{
		if (mInstance != 0 || !CSharpRuntime::IsGameplayActive())
			return;

		mInstance = CSharpRuntime::CreateInstance(GetOwner(), mScriptTypeName, mCallbacks);
		if (!CSharpRuntime::WriteFields(mInstance, mFields))
		{
			OnDestroy();
			return;
		}
		Dispatch(0);
	}

	void CSharpScript::OnEnable() { Dispatch(1); }
	void CSharpScript::OnDisable() { Dispatch(2); }
	void CSharpScript::OnUpdateBegin() { Dispatch(3); }
	void CSharpScript::OnUpdate() { Dispatch(4); }
	void CSharpScript::OnUpdateEnd() { Dispatch(5); }
	void CSharpScript::OnCollision(Entity& other) { DispatchContact(0, other); }
	void CSharpScript::OnCollisionEnd(Entity& other) { DispatchContact(1, other); }
	void CSharpScript::OnTriggerEnter(Entity& other) { DispatchContact(2, other); }
	void CSharpScript::OnTriggerExit(Entity& other) { DispatchContact(3, other); }
	void CSharpScript::OnRender() { Dispatch(8); }
	bool CSharpScript::UpdatesWhenPaused() const { return CSharpRuntime::UpdatesWhenPaused(mInstance); }

	void CSharpScript::Dispatch(int32 callback)
	{
		if ((mCallbacks & (1u << callback)) == 0)
			return;

		const Reference<Scene> scene = GetOwner().GetScene();
		CSharpRuntime::Invoke(mInstance, callback, scene ? scene->GetDeltaTime() : 0.0f);
	}

	void CSharpScript::DispatchContact(int32 phase, Entity& other)
	{
		// Collision begin kept its original callback bit; the later contact phases follow render (bit 8).
		const uint32 bit = phase == 0 ? 6u : 8u + static_cast<uint32>(phase);
		if ((mCallbacks & (1u << bit)) != 0)
			CSharpRuntime::Contact(mInstance, other, phase);
	}

	void CSharpScript::Rebind(uint64 instance, uint32 callbacks)
	{
		mInstance = instance;
		mCallbacks = callbacks;
		if (mInstance == 0)
			return;

		std::vector<ScriptingDetail::ScriptField> fields;
		if (CSharpRuntime::GetFields(mScriptTypeName, fields))
			mFields = std::move(fields);
		if (!mFields.empty())
			CSharpRuntime::ReadFields(mInstance, mFields);
	}

	void CSharpScript::Reflect(Reflector& reflector)
	{
		// Inspector edits and undo snapshots can reflect this same component recursively. Keep its
		// native field storage stable until the outer walk finishes.
		struct ReflectionGuard
		{
			bool& flag;
			bool previous;
			~ReflectionGuard() { flag = previous; }
		};
		ReflectionGuard guard { mReflecting, mReflecting };
		if (!mReflecting && mInstance != 0 && !mFields.empty())
		{
			// Managed code knows only resolved links; one still waiting for its scene to finish loading lives
			// here alone, and must survive the refresh.
			std::vector<ScriptingDetail::ScriptField> previous = std::move(mFields);
			if (!CSharpRuntime::ReadFields(mInstance, mFields))
				mFields = std::move(previous);
			else
				KeepPendingLinks(previous, mFields);
		}
		mReflecting = true;

		for (auto& field : mFields)
			ReflectField(reflector, field, field.name);

		if (mInstance != 0 && !mFields.empty())
			CSharpRuntime::WriteFields(mInstance, mFields);
	}

	void CSharpScript::KeepPendingLinks(const std::vector<ScriptingDetail::ScriptField>& previous,
		std::vector<ScriptingDetail::ScriptField>& current)
	{
		for (size_t index = 0; index < std::min(previous.size(), current.size()); index++)
		{
			const auto& before = previous[index];
			auto& after = current[index];
			if (before.name != after.name || before.kind != after.kind)
				continue;

			if (after.kind == ScriptingDetail::FieldKind::Entity && before.reference.savedIndex >= 0 && after.reference.target.expired())
				after.reference.savedIndex = before.reference.savedIndex;
			else if (after.kind == ScriptingDetail::FieldKind::List)
				KeepPendingLinks(before.elements, after.elements);
		}
	}

	void CSharpScript::ReflectField(Reflector& reflector, ScriptingDetail::ScriptField& field, const std::string& name)
	{
		using ScriptingDetail::FieldKind;
		switch (field.kind)
		{
			case FieldKind::Float: reflector.Field(name.c_str(), field.number); break;
			case FieldKind::Int: reflector.Field(name.c_str(), field.integer); break;
			case FieldKind::String: reflector.Field(name.c_str(), field.text); break;
			case FieldKind::Bool:
			{
				bool value = field.integer != 0;
				reflector.Field(name.c_str(), value);
				field.integer = value ? 1 : 0;
				break;
			}
			case FieldKind::Vector2: reflector.FieldVector2(name.c_str(), field.x, field.y); break;
			case FieldKind::Choice:
			{
				// A saved or typed name the enum no longer has would fail in managed code; keep the
				// last valid one instead, and say why.
				std::string value = field.text;
				reflector.FieldChoice(name.c_str(), value, field.options);
				if (std::find(field.options.begin(), field.options.end(), value) != field.options.end())
					field.text = value;
				else
					Log::Console(LogLevel::Error, "[C#] '" + value + "' is not an option of '" + mScriptTypeName
						+ "." + name + "'; kept '" + field.text + "'.");
				break;
			}
			case FieldKind::Entity: reflector.FieldEntity(name.c_str(), field.reference, field.component); break;
			case FieldKind::List:
			{
				int32 count = static_cast<int32>(field.elements.size());
				const bool visit = reflector.BeginList(name.c_str(), count);
				field.elements.resize(static_cast<size_t>(std::clamp(count, 0, ScriptingDetail::kMaxListLength)), field.Element());
				if (!visit)
					break;

				for (size_t index = 0; index < field.elements.size(); index++)
					ReflectField(reflector, field.elements[index], name + "[" + std::to_string(index) + "]");

				reflector.EndList();
				break;
			}
		}
	}

	void CSharpScript::Deserialize(const Serializer& serializer)
	{
		const auto defaults = mFields;
		try { Component::Deserialize(serializer); }
		catch (const std::exception& exception)
		{
			mFields = defaults;
			Log::Console(LogLevel::Error, "[C#] Incompatible saved fields for '" + mScriptTypeName
				+ "'; defaults restored: " + exception.what());
		}
	}

	void CSharpScript::OnDestroy()
	{
		if (mInstance != 0)
			CSharpRuntime::DestroyInstance(mInstance);

		mInstance = 0;
		mCallbacks = 0;
	}
}
