#include "Engine.h"
#include "Scene.h"

#include <Lion/Core/Clock.h>
#include <Lion/Logic/Entity.h>
#include <Lion/Physics/PhysicsWorld.h>
#include <Lion/Scripting/CSharpRuntime.h>

namespace Lion
{
    Scene::Scene()
        : mPhysicsWorld(MakeScope<PhysicsWorld>())
    {
    }

    Scene::~Scene() { CSharpRuntime::InvalidateScene(*this); }

    void Scene::Add(Reference<Entity> entity)
    {
        Attach(entity);
        entity->Awake();
    }

    void Scene::Attach(const Reference<Entity>& entity)
    {
        mEntities.push_back(entity);
        entity->mScene = shared_from_this();
    }

    void Scene::AddBatch(const std::vector<Reference<Entity>>& entities)
    {
        for (const auto& entity : entities) Attach(entity);
        for (const auto& entity : entities) entity->Awake();
    }

    void Scene::Remove(Reference<Entity> entity)
    {
        if (!entity)
            return;

        // An entity takes its whole subtree with it.
        const std::vector<Entity*> children = entity->GetChildren();

        for (Entity* child : children)
            Remove(child);

        // Deferred: the actual removal happens at the end of the frame (see FlushPendingRemoval).
        mPendingRemoval.push_back(std::move(entity));
    }

    void Scene::Remove(Entity* entity)
    {
        // Keep the owning reference alive in the pending list until it is flushed.
        for (const auto& candidate : mEntities)
        {
            if (candidate.get() == entity)
            {
                Remove(candidate);
                return;
            }
        }
    }

	Reference<Entity> Scene::FindEntity(const std::string& name) const
	{
		const auto found = std::find_if(mEntities.begin(), mEntities.end(),
			[&](const Reference<Entity>& entity) { return entity->GetName() == name; });
		return found == mEntities.end() ? nullptr : *found;
	}

    void Scene::SetGravity(const glm::vec2& gravity)
    {
        mPhysicsWorld->SetGravity(gravity);
    }

    glm::vec2 Scene::GetGravity() const
    {
        return mPhysicsWorld->GetGravity();
    }

    void Scene::Clear()
    {
        for (auto& entity : mEntities)
        {
            entity->DetachFromHierarchy();
            entity->Destroy();
        }

        // Nobody survives a clear to be told a contact ended.
        mPhysicsWorld->DiscardReleased();

        for (auto& entity : mEntities)
            CSharpRuntime::InvalidateEntity(*entity);

        mEntities.clear();
        mPendingRemoval.clear();
        CSharpRuntime::InvalidateScene(*this);
    }

    void Scene::Reorder(const Reference<Entity>& moved, const Entity* before)
    {
        if (!moved || moved.get() == before)
            return;

        const auto source = std::find(mEntities.begin(), mEntities.end(), moved);

        if (source == mEntities.end())
            return;

        // Null means "to the end", which is what dropping past the last row asks for.
        auto destination = mEntities.end();

        if (before)
        {
            destination = std::find_if(mEntities.begin(), mEntities.end(),
                [before](const Reference<Entity>& entity) { return entity.get() == before; });

            if (destination == mEntities.end())
                return;
        }

        // splice moves the node itself: the entity is never copied, destroyed or recreated, and every
        // reference held to it elsewhere goes on pointing at the same object.
        mEntities.splice(destination, mEntities, source);
    }

    void Scene::OnUpdate(float32 deltaTime, bool paused)
    {
        if (deltaTime < 0.0f)
            deltaTime = Clock::GetDeltaTime();

        mDeltaTime = deltaTime;

        for (auto& entity : mEntities)
            entity->UpdateBegin(paused);

        for (auto& entity : mEntities)
            entity->Update(paused);

        for (auto& entity : mEntities)
            entity->UpdateEnd(paused);

        // Advance the simulation, then reflect the results on the entities and fire collisions.
        if (!paused)
            mPhysicsWorld->Step(deltaTime);

        CSharpRuntime::FlushComponentRemovals();
        FlushPendingRemoval();
    }

    void Scene::OnRender()
    {
        for (auto& entity : mEntities)
            entity->Render();
    }

    void Scene::FlushRemovals()
    {
        FlushPendingRemoval();
    }

    void Scene::FlushPendingRemoval()
    {
        // A departing entity stays listed until the survivors of its contacts and trigger overlaps have been
        // told, so their callbacks can still name it. Those callbacks may remove more entities: another pass
        // takes them.
        do
        {
            std::vector<Reference<Entity>> departing;
            departing.swap(mPendingRemoval);

            for (auto& entity : departing)
            {
                if (entity->mDestroying || std::find(mEntities.begin(), mEntities.end(), entity) == mEntities.end())
                {
                    entity = nullptr;
                    continue;
                }

                entity->DetachFromHierarchy();
                entity->Destroy();
            }

            mPhysicsWorld->DispatchReleased();

            for (const auto& entity : departing)
            {
                if (!entity)
                    continue;

                mEntities.remove(entity);
                CSharpRuntime::InvalidateEntity(*entity);
            }
        }
        while (!mPendingRemoval.empty());
    }
}
