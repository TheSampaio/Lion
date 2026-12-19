#pragma once

#include <Lion/Logic/Component.h>
#include <Lion/Scripting/ScriptField.h>

namespace Lion
{
	// Named managed lifecycle adapter. Authored fields stay native while gameplay is dormant.
	class CSharpScript final : public Component
	{
	public:
		LION_API explicit CSharpScript(const std::string& typeName);
		LION_API ~CSharpScript();

		LION_API void OnAwake() override;
		LION_API void OnEnable() override;
		LION_API void OnDisable() override;
		LION_API void OnUpdateBegin() override;
		LION_API void OnUpdate() override;
		LION_API void OnUpdateEnd() override;
		LION_API void OnCollision(Entity& other) override;
		LION_API void OnCollisionEnd(Entity& other) override;
		LION_API void OnTriggerEnter(Entity& other) override;
		LION_API void OnTriggerExit(Entity& other) override;
		LION_API void OnRender() override;
		LION_API bool UpdatesWhenPaused() const override;
		uint64 GetInstance() const { return mInstance; }
		LION_API void OnDestroy() override;
		LION_API void Reflect(Reflector& reflector) override;
		LION_API void Deserialize(const Serializer& serializer) override;

	private:
		friend class CSharpRuntime;

		std::string mScriptTypeName;
		uint64 mInstance = 0;
		uint32 mCallbacks = 0;
		std::vector<ScriptingDetail::ScriptField> mFields;
		bool mReflecting = false;

		void ReflectField(Reflector& reflector, ScriptingDetail::ScriptField& field, const std::string& name);
		static void KeepPendingLinks(const std::vector<ScriptingDetail::ScriptField>& previous,
			std::vector<ScriptingDetail::ScriptField>& current);
		void Dispatch(int32 callback);
		void DispatchContact(int32 phase, Entity& other);

		// Points this adapter at the instance a reload created for it (0 when its type disappeared) and
		// refreshes the field schema the new build declares.
		void Rebind(uint64 instance, uint32 callbacks);
	};
}
