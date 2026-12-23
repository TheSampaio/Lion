#pragma once

#include <filesystem>
#include <functional>
#include <future>
#include <optional>
#include <unordered_map>
#include <unordered_set>

#include <Lion/Lion.h>
#include <Lion/Core/DynamicLibrary.h>
#include <Lion/Logic/Reflector.h>

#include <imgui/imgui.h>
#include <ImGuizmo.h>

#include "../ProjectExporter.h"

// Root editor layer: sets up the window, renders a scene into a framebuffer and draws the
// docked editor UI (menu bar + panels), displaying the framebuffer inside the Viewport panel.
class EditorLayer : public Lion::Layer
{
public:
	void OnAttach() override;
	void OnCreate() override;
	void OnUpdate() override;
	void OnRender() override;
	void OnDetach() override;
	void OnEvent(Lion::Event& event) override;

private:
	// Rebindable editor shortcuts. Each action holds a key plus modifier flags; the Shortcuts panel
	// lets the user change them, and the handlers query them via IsShortcutPressed.
	// New actions are appended so indices already saved in shortcuts.cfg stay valid.
	enum class ShortcutAction
	{
		Undo, Redo, Play, Stop, OpenWindowSettings,
		GizmoMove, GizmoRotate, GizmoScale, RenameEntity, DeleteEntity,
		Pause, ToggleColliders,
		CopyEntity, PasteEntity, DuplicateEntity,
		ToolSelect,
		ReloadModule,
		StepFrame, CompileModule,
		ToggleHierarchy, ToggleProject, ToggleConsole, ToggleStatistics, ToggleProperties,
		NewScene, OpenScene, SaveScene, SaveSceneAs,
		Deselect,
		NewProject, OpenProject,
		FocusSelection,
		OpenProjectSettings,
		CutSelection, NewFolder,
		ViewLit, ViewUnlit, ViewWireframe,
		TogglePlaySelection,
		Count
	};

	// Viewport tools, mirroring the Q/W/E/R row in the top-left corner.
	enum class Tool { Select, Move, Rotate, Scale };
	enum class ViewportMode { Lit, Unlit, Wireframe };

	// A dock-layout change requested from the menu, deferred to the top of the next frame.
	enum class LayoutRequest { None, Reset, Load };

	struct Keybind
	{
		ImGuiKey key = ImGuiKey_None;
		bool ctrl = false;
		bool shift = false;
		bool alt = false;
	};

	Keybind mBinds[static_cast<int>(ShortcutAction::Count)];
	int mRebindingIndex = -1;  // Index of the action currently capturing a new key (-1 = none).

	bool mOpenWindowSettingsPopup = false;
	bool mOpenProjectSettingsPopup = false;
	bool mLayoutInitialized = false;
	bool mFocusViewport = false;   // Set at boot, consumed a frame later: focus cannot be claimed while the panels are still appearing.

	// Panels the View menu can hide. The Viewport is not among them: hiding the thing being edited is
	// not a view option. A panel closed with its own X flips the same flag, so the menu always agrees
	// with what is on screen.
	bool mShowHierarchy = true;
	bool mShowProject = true;
	bool mShowConsole = true;
	bool mShowStatistics = true;
	bool mShowProperties = true;

	// The panels, in the order the shortcuts number them — which traces the default layout: down the
	// left column, along the bottom, then down the right one. One table, so the View menu and the
	// shortcut handler cannot disagree about what exists.
	struct Panel
	{
		// What ImGui is told, and what a person is told. A window is identified by its name, so the icon and
		// the trailing "###id" are part of it — the id is what keeps a saved layout pointing at the same
		// window when the icon or the wording changes. The label is what a menu shows: an icon in a list of
		// checkboxes is decoration, and decoration in a list is noise.
		const char* window;
		const char* label;
		bool EditorLayer::* visible;
		ShortcutAction shortcut;
	};

	static const Panel kPanels[5];

	// Dock layouts, Unity-style: the built-in default plus any the user saved under "Layouts/".
	// Switching one in tears down every dock node, so the menu only records the request here and
	// ApplyPendingLayout consumes it before the next frame submits a window.
	LayoutRequest mLayoutRequest = LayoutRequest::None;
	std::string mLayoutToLoad;
	unsigned int mDockspaceId = 0;   // Captured each frame, so the deferred rebuild can address it.
	bool mOpenSaveLayoutPopup = false;
	char mLayoutName[64] = {};

	// "New Component": scaffolds a component class through the selected language backend. The Add
	// Component popup only records the request, since it closes on click and takes the modal's ID scope.
	bool mOpenNewComponentPopup = false;
	char mNewComponentName[64] = {};
	char mNewComponentFolder[64] = "Scripts";   // Where it lands, under the game's assets.
	int mNewComponentLanguage = 0;                // Index into ComponentScripts::Languages().

	// Project Manager (opened from the title-bar project tab): the game the editor has open, the ones it
	// has opened before, and the fields of the "New Project" form. The recents are read at startup and
	// kept newest-first; a project opened or created moves to the front.
	bool mOpenProjectManagerPopup = false;
	std::vector<std::string> mRecentProjects;
	char mNewProjectName[64] = {};
	char mNewProjectLocation[512] = {};

	// The scenes opened or saved before, newest first, for the File menu's Recent Scenes.
	std::vector<std::string> mRecentScenes;
	bool mConsoleAutoScroll = true;
	bool mConsoleStickToBottom = true;   // Following the tail; set false when the user scrolls up, true again at the bottom.
	bool mConsoleShowErrors = true;    // Console severity filters (Error/Fatal, Warning, everything else).
	bool mConsoleShowWarnings = true;
	bool mConsoleShowInfo = true;

	bool mConsoleCollapse = true;      // Unity's: identical lines become one line with a count.
	bool mConsoleClearOnPlay = true;

	// Console rendering: only the entries passing the filters are indexed here, and a list clipper
	// draws just the visible slice, so a full history costs the same as a screenful. When collapsed, the
	// index is the last occurrence of a message and the count beside it is how many there were.
	std::vector<int> mConsoleVisible;
	std::vector<int> mConsoleCounts;
	int mConsoleSelected = -1;
	size_t mConsoleLastTotal = 0;   // Total lines logged as of the last drawn frame; drives the tail follow.
	bool mPlaying = false;
	bool mPaused = false;        // In play mode but the simulation is halted.
	bool mStepFrame = false;     // Advance the paused simulation by exactly one frame, then halt again.
	bool mPlaySelectionMode = false; // Explicit opt-in: game UI clicks never edit the scene by accident.
	bool mShowColliders = false;  // Collider outlines are a debug view, off until enabled in Settings.
	bool mRenameFocus = false;   // Request keyboard focus on the inline rename field for one frame.
	bool mScaleUniform = false;  // The Transform's scale padlock: the three axes move together.
	Tool mTool = Tool::Move;

	// The game module, loaded at startup so its components register with the engine and appear in the
	// Add Component list. Held for the editor's lifetime, so the game's code stays mapped.
	Lion::DynamicLibrary mGameModule;

	Lion::Reference<Lion::CameraOrthographic> mCamera;

	// Where the editor is looking, and how closely — the viewport's own camera, which is not the game's.
	// Panning and zooming move these; a running game frames itself through its own Camera2D instead.
	glm::vec2 mViewCenter{ 0.0f, 0.0f };
	Lion::float32 mViewZoom = 1.0f;
	ViewportMode mViewportMode = ViewportMode::Lit;

	// Navigating the viewport, Godot-style: drag with the middle button (or space held) to pan, wheel to
	// zoom about the cursor, F to frame the selection.
	void HandleViewportNavigation(const ImVec2& imageMin, const ImVec2& imageSize, bool hovered);

	// Frames the selection — or the whole scene when nothing is selected — the way Godot's F does.
	void FocusViewportOnSelection();

	// The world point under a viewport pixel, at the current view. Zooming about the cursor is holding
	// this fixed while the zoom changes around it.
	glm::vec2 ViewportToWorld(const ImVec2& screen, const ImVec2& imageMin, const ImVec2& imageSize) const;
	Lion::Reference<Lion::Scene> mScene;
	Lion::Reference<Lion::Framebuffer> mFramebuffer;
	// The selection, and the one entity in it that everything single-target reads: the last one clicked.
	// The Inspector shows that one and writes to all of them, which is what "editing what they have in
	// common" means — the others are only touched where they have the same thing to touch.
	Lion::Reference<Lion::Entity> mSelectedEntity;
	std::vector<Lion::Reference<Lion::Entity>> mSelection;

	Lion::Reference<Lion::Entity> mRenamingEntity;  // Entity whose name is being edited inline (F2 / context menu).
	char mHierarchyFilter[64] = {};                 // The Hierarchy's search box: a name, or part of one.
	std::string mScenePath;                         // The scene on disk, empty until it has been saved once.
	bool mSceneDirty = false;                       // The open scene differs from its last successful save/load.
	std::string mSavedSceneSnapshot;                // Lets undo/redo recognize the last saved state exactly.
	bool mEditingAssembly = false;                  // The current document is one reusable entity definition.
	bool mAssemblyDirty = false;                    // Authored hierarchy differs from the last explicit save.
	std::string mPendingAssemblyPath;               // Opened after panels finish drawing; hierarchy iteration stays valid.
	bool mPendingAssemblyReturn = false;             // Restored after panels finish drawing for the same reason.
	bool mOpenUnsavedDocumentPopup = false;
	std::function<void()> mPendingDocumentAction;
	std::string mPendingScenePath;                  // Loaded after the selected project's module is ready.
	glm::vec2 mViewportSize{ 0.0f, 0.0f };
	Lion::Vector mViewportMenuPosition;   // Where the mouse was when the viewport's context menu opened.

	// Where the viewport's image landed on screen. The play-mode dim darkens everything but this.
	ImVec2 mViewportImageMin{ 0.0f, 0.0f };
	ImVec2 mViewportImageMax{ 0.0f, 0.0f };

	// The engine's mark. Loaded once and scaled everywhere it is drawn — the title bar, the toasts — so it
	// is loaded as a picture and not as a sprite: nearest-neighbour is how a scaled logo turns to gravel.
	Lion::Reference<Lion::Texture> mLogo;

	// The toasts, oldest first. A 'busy' one spins and stays until what it is waiting on answers; the
	// answer is a toast of its own, stacked above whatever is still on screen rather than in place of it.
	struct Toast
	{
		std::string message;
		float time = 0.0f;
		bool busy = false;
		unsigned int id = 0;   // Its window's name is built from this: ImGui identifies a window by its name.
	};

	std::vector<Toast> mToasts;
	unsigned int mNextToastId = 1;

	// A panel reports its size while a split is being dragged, and only then. The sizes are kept from the
	// last frame so a change can be noticed at all.
	std::unordered_map<std::string, ImVec2> mPanelSizes;
	std::vector<std::string> mResizingPanels;

	// Undo/redo history. One timeline holds two kinds of thing, so a single Ctrl+Z walks back through the
	// last edit whatever it was: a scene change carries the scene as JSON, a panel resize carries the dock
	// layout as an ImGui ini. mPendingSnapshot holds the pre-edit scene captured at the start of a
	// continuous edit (gizmo/drag), committed once the edit ends.
	enum class EditKind { Scene, Layout };

	struct EditState
	{
		EditKind kind;
		std::string data;   // Scene JSON, or the ini text SaveIniSettingsToMemory produced.
	};

	// Prefab-style isolation keeps the scene alive while its Assembly is edited. Returning restores the
	// exact unsaved scene, selection, viewport and edit history that were in hand before entering it.
	struct AssemblyNavigationState
	{
		std::string scenePath;
		std::string sceneData;
		std::string savedSceneSnapshot;
		Lion::int32 selectedEntity = -1;
		glm::vec2 viewCenter{ 0.0f, 0.0f };
		Lion::float32 viewZoom = 1.0f;
		std::vector<EditState> undoStack;
		std::vector<EditState> redoStack;
		std::string pendingSnapshot;
		std::unordered_set<std::string> hierarchyExpanded;
		bool hasPending = false;
		bool sceneDirty = false;
	};

	std::vector<EditState> mUndoStack;
	std::vector<EditState> mRedoStack;
	std::string mPendingSnapshot;
	std::optional<AssemblyNavigationState> mAssemblyNavigation;

	// A panel resize is one undoable step, and it is bracketed by the mouse: the layout is snapshotted when
	// the button goes down, and pushed onto the history when it comes up if a resize happened between.
	std::string mLayoutBeforePress;
	bool mResizedThisPress = false;
	bool mHasPending = false;

	// Snapshot of the edited scene captured when entering Play mode, restored on Stop.
	std::string mPlaySnapshot;

	// Serialized entity held by Ctrl+C, pasted by Ctrl+V.
	std::string mEntityClipboard;

	// Content Browser: the folder currently being browsed, relative to the resource root, and the two
	// things one can be in the middle of doing to what is in it.
	std::string mProjectPath;
	std::string mRenamingAsset;                // Relative path of the entry being renamed in place.
	char mAssetRenameBuffer[128] = {};
	bool mAssetRenameFocus = false;
	std::vector<std::string> mAssetsToDelete;  // Relative paths awaiting the confirmation modal.
	std::string mSelectedAsset;                // Relative path selected in the Content Browser.
	std::vector<std::string> mAssetSelection;
	std::vector<std::string> mAssetClipboard;  // Relative source paths copied or cut in the Content Browser.
	bool mAssetClipboardCut = false;
	bool mShowAssetExtensions = false;         // Content Browser defaults to concise, extension-free labels.
	bool mProjectFocused = false;               // Routes shared editing shortcuts to the Content Browser.
	bool mHierarchyFocused = false;             // Routes folder creation to the Scene Hierarchy.
	bool mViewportFocused = false;              // Routes contextual display shortcuts to the viewport.

	// The project's named input actions. They live under Assets/Config so the same resource-relative file
	// is copied into a standalone build and loaded by the engine before the first game layer is created.
	std::vector<Lion::InputAction> mInputActions;
	char mInputFilter[64] = {};
	char mNewInputAction[64] = {};
	int mInputBindingAction = -1;
	int mInputBindingIndex = -1;
	bool mOpenInputBindingPopup = false;
	Lion::InputBinding mInputBindingDraft;
	std::string mProjectSettingsError;

	// What is in that folder, read once and kept.
	//
	// The panel used to walk the directory twice per frame — two round trips to the file system for a list
	// that changes when somebody changes it, which is almost never. It was the most expensive thing the
	// editor did, by a distance. Now the list is read when the folder changes, when the editor changes
	// something in it, and otherwise only when the folder's own timestamp says a stranger did.
	struct AssetEntry
	{
		std::string name;
		std::string path;   // Relative to the resource root, which is what everything else here speaks in.
		bool directory = false;
	};

	std::vector<AssetEntry> mProjectEntries;
	std::string mProjectScannedPath;                       // The folder mProjectEntries was read from.
	std::filesystem::file_time_type mProjectStamp;         // Its modification time when it was read.
	double mProjectPollTime = 0.0;                         // When the timestamp was last checked.
	bool mProjectDirty = true;                             // The editor changed something; read it again.
	std::unordered_map<std::string, std::filesystem::file_time_type> mAssemblyStamps;
	double mAssemblyPollTime = 0.0;

	// Hierarchy tree state, applied after the tree is drawn (never mutate it mid-iteration).
	std::unordered_map<Lion::Entity*, Lion::Reference<Lion::Entity>> mEntityLookup;
	std::unordered_map<Lion::Entity*, std::string> mHierarchyEntityKeys;
	std::unordered_set<std::string> mHierarchyExpanded;
	std::unordered_map<std::string, std::unordered_set<std::string>> mAssemblyHierarchyExpanded;
	Lion::Reference<Lion::Entity> mEntityToDelete;
	bool mDeleteOnlyTarget = false;   // Cut removes the copied row, while Delete removes the selection.
	Lion::Entity* mReparentChild = nullptr;
	Lion::Entity* mReparentTarget = nullptr;   // Null target with mReparentChild set means "to root".
	bool mReparentRequested = false;

	// A row dropped between two rows rather than onto one: the entity moved, the row it landed against,
	// which side of it, and the parent that row belongs to — ordering is a sibling affair, so the moved
	// entity joins that parent before taking its place in the order.
	Lion::Entity* mReorderMoved = nullptr;
	Lion::Entity* mReorderBefore = nullptr;
	Lion::Entity* mReorderParent = nullptr;
	bool mReorderAfter = false;
	bool mReorderRequested = false;

	static constexpr size_t kMaxUndo = 100;

	void LoadProjectDefaultScene(const std::filesystem::path& project);
	void LoadPendingProjectScene();
	void RenderScene();
	void DrawUI();
	// The editor draws its own caption: the engine's mark, the menus and the window's buttons. Two rows
	// tall, which is what gives the mark room to be seen.
	static constexpr float kTitleBarHeight = 52.0f;

	// One button of the three the window ends with, and the room the project's name is given to sit clear of
	// them. Shared, because the caption places things against the buttons and the buttons are drawn elsewhere.
	static constexpr float kWindowButton = 46.0f;
	static constexpr float kProjectGap = 128.0f;

	// The tab the project's name sits in: how far its box reaches past the text, and how round it is where it
	// leaves the window's top edge.
	static constexpr float kProjectPadding = 14.0f;
	static constexpr float kProjectRounding = 6.0f;

	// How far after the last menu the scene's name begins on the row below.
	static constexpr float kSceneGap = 64.0f;

	// The docks that float over the viewport: a square button, the room the dock leaves around its row of
	// them, and how far the dock itself sits from the edge of the image.
	// The viewport toolbar docks: a 24px hit target around a 16px icon, in a compact bar.
	static constexpr float kDockButton = 24.0f;
	static constexpr float kDockPadding = 3.0f;
	static constexpr float kDockSpacing = 3.0f;
	static constexpr float kDockMargin = 10.0f;

	// What the File menu does, and what its keys do — one function each, called by both.
	void NewScene();
	void OpenScene();
	void SaveScene();
	void SaveSceneAs();

	// A floating dock over the viewport's image: a rounded panel with a row of square icon buttons in it.
	// The width has to be known before the buttons are drawn, because a dock is placed against an edge or a
	// centre line, so it is worked out from the count.
	static Lion::float32 ToolbarDockWidth(int count);
	static void BeginToolbarDock(const Lion::char8* id, const ImVec2& position, int count);
	static void EndToolbarDock();
	bool ToolbarButton(const Lion::char8* id, const Lion::char8* icon, bool active, bool enabled, const Lion::char8* tooltip);

	void DrawTitleBar();

	// Draws the menus in the given rectangle and answers where they ended, which is where the row below picks
	// up: the scene's name follows the menus, and only the menus know how wide they were.
	Lion::float32 DrawMenuBar(const ImVec2& barMin, const ImVec2& barMax);
	void DrawWindowButtons(const ImVec2& barMin, Lion::float32 barWidth, Lion::float32 rowHeight);
	void EndPropertiesPanel();   // Closes the fields, states what is selected, and closes the panel.
	// Restores an undo entry, scene or layout, and returns what to push onto the opposite stack.
	EditState CaptureCurrent(EditKind kind) const;
	void RestoreState(const EditState& state);

	void DrawStatusBar();   // The bar along the bottom: what is open, and which engine has it open.
	void DrawViewport();
	// The box around what is selected, drawn over the image for every entity in the selection.
	void DrawSelectionOutline(const ImVec2& imageMin, const ImVec2& imageSize);
	void DrawColliderOverlays(const ImVec2& imageMin, const ImVec2& imageSize);

	// What a Camera2D frames, and the box it may not look past — drawn the way Godot draws them, so a
	// camera is something you can see the reach of rather than guess at.
	void DrawCameraOverlays(const ImVec2& imageMin, const ImVec2& imageSize);
	void DrawHierarchy();
	void DrawEntityNode(const Lion::Reference<Lion::Entity>& entity);
	void DrawProperties();
	void DrawStatistics();
	void DrawConsole();
	void DrawProject();

	// One row of the Content Browser — a folder or a file. Returns whether it was activated, which the
	// caller reads as "enter this folder" when it was a double click.
	bool DrawAssetEntry(const std::string& name, const std::string& assetPath, bool folder);

	void CreateAssetFolder();
	void BeginRenameAsset(const std::string& assetPath);
	void SetAssetSelection(const std::string& assetPath);
	void AddToAssetSelection(const std::string& assetPath);
	void SelectAssetRangeTo(const std::string& assetPath);
	bool IsAssetSelected(const std::string& assetPath) const;
	void CopyAsset(bool cut);
	void PasteAsset();
	void DuplicateAsset();
	void OpenAssetInFileExplorer(const std::string& assetPath) const;

	// Reads the browsed folder into mProjectEntries, directories first.
	void ScanProjectDirectory(const std::filesystem::path& directory);
	void RenameAsset(const std::string& assetPath, const std::string& name);
	void DrawDeleteAssetPopup();   // Deleting a file is not an undo step, so it is a question first.
	void DrawWindowSettings();
	void DrawWindowGeneralSettings();
	void DrawShortcutsTab();
	void DrawProjectSettings();
	void DrawProjectGeneralSettings();
	void DrawInputSettings();
	void DrawInputBindingPopup();
	void LoadProjectInputMap();
	void SaveProjectInputMap();
	void LoadEditorSettings();
	void SaveEditorSettings() const;

	// Drawn over the panels rather than in one of them.
	void DrawPlayModeDim();        // Everything but the game goes dark while the game is running.
	void DrawPanelSizeOverlay();   // A panel's size, in pixels, while it is being resized.
	void DrawToast();              // What the editor is doing that takes long enough to say so.
	void PushToast(const std::string& message, bool busy);
	void DismissBusyToasts();      // What was being waited on has answered.

	void BuildDefaultLayout(unsigned int dockspaceId);

	// Dock layout management (Editor > Layouts). A layout is just an imgui.ini saved under
	// "Layouts/<name>.ini", so loading one restores every panel's dock node, position and size.
	void ApplyPendingLayout();                        // Consumes a pending reset/load, before any window is drawn.
	void DrawLayoutMenu();                            // The "Layouts" submenu: default, saved ones, save, delete.
	void DrawLayoutPopups();                          // The "Save Layout" modal, drawn at the root.
	void SaveLayout(const std::string& name) const;
	std::vector<std::string> SavedLayouts() const;    // Names of the layouts on disk, sorted.

	static std::string LayoutPath(const std::string& name);
	static bool IsValidLayoutName(const std::string& name);  // Rejects names that would escape the folder.

	// "New Component" (Unreal-style): name the type and choose a source language. The current C++
	// backend writes .h/.cpp files and compiles them into the game module; another language plugs into
	// the same boundary without changing scenes, reflection, or the Add Component registry.
	void DrawNewComponentPopup();
	bool GenerateComponent(const std::string& name, const std::string& folder);

	// Project Manager. The editor opens on the built-in Sandbox, and these let it hold more than one game:
	// switch to a project already on disk, scaffold a fresh one from a template, and remember the ones
	// visited so they are a click away next time. Switching repoints the assets, scenes and scripts; the
	// compiled game module is shared until a per-project build gives each project its own.
	void DrawProjectManagerPopup();
	void OpenProject(const std::filesystem::path& folder);
	bool CreateProject(const std::string& name, const std::filesystem::path& location);
	void BrowseForProject();   // The folder picker, then OpenProject — what the File menu and its key call.
	void LoadRecentProjects();
	void RememberRecentProject(const std::filesystem::path& folder);

	// Recent scenes, mirrored on the projects: read at startup, updated by every open and save-as, shown
	// in the File menu. LoadScene is the one door a scene comes in through — the Open dialog, a recent
	// entry and the command line all land here, so all of them are remembered.
	bool LoadScene(const std::string& path);
	bool LoadAssembly(const std::string& path);
	bool ReturnFromAssembly();
	bool SaveAssembly();
	void SaveAssemblyAs();
	void DrawUnsavedDocumentPopup();
	bool ConfirmDocumentChange(std::function<void()> action);
	bool IsDocumentDirty() const;
	void RequestEditorClose();
	bool OnWindowClose(const Lion::EventWindowClose& event);
	void CreateAssembly(const Lion::Reference<Lion::Entity>& entity = nullptr, bool widget = false);
	Lion::Reference<Lion::Entity> InstantiateAssembly(const std::string& assetPath,
		Lion::Entity* parent = nullptr, const Lion::Vector* position = nullptr);
	void ResetAssemblyTracking();
	void PollAssemblyChanges();
	Lion::Entity* LinkedAssemblyRoot(Lion::Entity* entity) const;
	const Lion::Entity* LinkedAssemblyRoot(const Lion::Entity* entity) const;
	bool IsLinkedAssemblyEntity(const Lion::Entity* entity) const;
	void LoadRecentScenes();
	void SaveRecentScenes() const;
	void RememberRecentScene(const std::string& path);

	// Game module lifecycle. LoadGameModule loads a copy of Game.dll, leaving the original writable so
	// it can be rebuilt while the editor runs; ReloadGameModule swaps in that rebuild, taking the
	// scene out and back through its serialized form so no object outlives the code behind it. During
	// Play it swaps only the module's components and the C# build, keeping the running scene.
	bool LoadGameModule();
	void ReloadGameModule();
	void ReloadGameplayInPlace();

	// Copies the module to load next to the editor's data, returning the copy, or nothing when there is no
	// module or the copy failed. The loaded copy is locked, so this runs only while no module is loaded.
	std::filesystem::path StageGameModule();

	// Drops the module and everything that is code inside it — the registries' factories, and the
	// components whose vtables live there. A reload does this before loading the rebuilt module; the
	// editor does it before closing, because the process would otherwise unmap the library first.
	void UnloadGameModule();

	// Advances a paused simulation by a single frame (entering the paused state if it was running).
	void StepOneFrame();

	// Rebuilds the game module and reloads it, so a code change lands without leaving the editor. The
	// build runs on a worker thread; PollGameBuild picks up the result on the main thread, which is
	// where the reload has to happen. Nothing else may touch the module while a build is in flight.
	void CompileGameModule();
	void PollGameBuild();

	struct GameBuild
	{
		int exitCode = 0;
		std::string output;
	};

	std::future<GameBuild> mGameBuild;
	bool mBuilding = false;

	bool mOpenExportPopup = false;
	char mExportLocation[512] = {};
	char mExportExecutableName[128] = {};
	bool mExportSealAssets = true;
	bool mExportIncludeLicenses = true;
	bool mExportIncludeIcons = true;
	std::future<ProjectExporter::Result> mExport;
	bool mExporting = false;
	void DrawExportPopup();
	void StartExport();
	void PollExport();

	// Draws a collapsing header for a component with a right-aligned "X" remove button and
	// drag-to-reorder support. Returns whether the body is open; sets removeRequested when the X is
	// pressed, and sets dragFrom/dragTo when a header is dropped onto this one.
	bool DrawComponentHeader(const Lion::char8* icon, const Lion::char8* name, int index, bool& removeRequested, int& dragFrom, int& dragTo);

	// Draws a scalar property row: the label, the field, and the revert arrow that puts the default
	// back — which only appears while the value is not it. Pass no default for a field that has none
	// worth reverting to (a collider's extents), and the row keeps the arrow's slot without one.
	// Returns whether the value changed.
	bool DrawFloatProperty(const Lion::char8* label, Lion::float32& value, Lion::float32 speed,
		Lion::float32 minimum, Lion::float32 maximum, std::optional<Lion::float32> defaultValue);

	// Draws a vector editor with coloured axis buttons (Unity/Godot-style): X red, Y green, Z blue.
	// Clicking an axis button resets that component to resetValue, and the revert arrow at the end of the
	// row resets them all — it only appears while they are not all resetValue, the field's default.
	//
	// Pass 'uniform' for a row that can be locked (the Scale): while it is set, editing one axis moves the
	// others by the same proportion. Two axes are all a 2D transform has; three remain for what genuinely
	// has a third. Returns whether any value changed.
	bool DrawVectorControl(const char* label, float* values, int count, float speed, float resetValue, bool* uniform = nullptr);
	bool DrawVec3Control(const char* label, float values[3], float speed, float resetValue, bool* uniform = nullptr);

	// The Transform's own vector row, Godot-style: the property named on the left, each component stacked
	// on its own line with a lowercase coloured axis letter and a unit ("px", "°"), and the row-end
	// widgets — the scale's lock, the revert arrow — centred against the whole group. Stacking reads far
	// better than three fields crammed across one line, which is the shape a 2D transform never needed.
	// 'unit' is the suffix each field wears; 'uniform' turns on the scale padlock. Returns whether any
	// value changed.
	bool DrawTransformVector(const char* label, float* values, int count, float speed, float resetValue,
		const char* unit, bool* uniform = nullptr, int axisBase = 0);

	// Undo/redo helpers. RecordSnapshot is for discrete actions (add/delete); BeginEdit/CommitEdit
	// group a continuous edit (a gizmo or slider drag) into a single undo step.
	void RecordSnapshot();
	void BeginEdit();
	void CommitEdit();
	void Undo();
	void Redo();
	void HandleShortcuts();

	// Selection. One entity is the primary — the last one clicked — and the rest ride along with it.
	// Every assignment goes through these, so the two can never disagree about what is selected.
	void SetSelection(const Lion::Reference<Lion::Entity>& entity);      // Replaces the selection (or clears it, with null).
	void AddToSelection(const Lion::Reference<Lion::Entity>& entity);    // Ctrl+click: adds, or removes if already in.
	void SelectRangeTo(const Lion::Reference<Lion::Entity>& entity);     // Shift+click: everything between the primary and this one.
	bool IsSelected(const Lion::Entity* entity) const;

	// Commits an inline rename. One entity takes the name as typed; a whole selection takes it numbered,
	// which is what Windows does when several things are given one name.
	void RenameSelection(const std::string& name, const Lion::Reference<Lion::Entity>& renamed);

	// Runs 'apply' over every selected entity that carries a T, so an edit made on the one being shown
	// lands on the ones that have the same thing to change.
	template<typename T, typename Apply>
	void ApplyToSelection(Apply apply)
	{
		for (const auto& entity : mSelection)
		{
			if (IsLinkedAssemblyEntity(entity.get()))
				continue;

			if (T* component = entity->GetComponent<T>())
				apply(component);
		}
	}

	// Box and circle colliders share the trigger switch, taking effect when the shape is next created, and
	// their collision layer and mask, which apply live.
	template<typename T>
	void DrawColliderFilterProperties(const T* collider);

	// The same idea for a component the editor was never compiled against: it cannot call a setter it does
	// not know the name of, so it hands the other components the field's name and value and lets them find
	// it themselves. That is what describing a field bought.
	void ApplyReflectedField(const std::string& typeName, const Lion::char8* field, Lion::float32 value);
	void ApplyReflectedField(const std::string& typeName, const Lion::char8* field, Lion::int32 value);
	void ApplyReflectedField(const std::string& typeName, const Lion::char8* field, bool value);
	void ApplyReflectedField(const std::string& typeName, const Lion::char8* field, const std::string& value);
	void ApplyReflectedField(const std::string& typeName, const Lion::char8* field, const Lion::Vector& value);
	void ApplyReflectedField(const std::string& typeName, const Lion::char8* field, const Lion::EntityReference& value);
	void ApplyReflectedListCount(const std::string& typeName, const Lion::char8* field, Lion::int32 count);
	void ApplyReflectorToSelection(const std::string& typeName, Lion::Reflector& setter);

	// Draws a component's described fields into the Inspector. The component names them; this puts the
	// right widget on each and writes the edit through to the rest of the selection.
	class InspectorReflector : public Lion::Reflector
	{
	public:
		InspectorReflector(EditorLayer& editor, const std::string& typeName)
			: mEditor(editor), mTypeName(typeName) {}

		void Field(const Lion::char8* name, Lion::float32& value) override;
		void Field(const Lion::char8* name, Lion::int32& value) override;
		void Field(const Lion::char8* name, bool& value) override;
		void Field(const Lion::char8* name, std::string& value) override;
		void Field(const Lion::char8* name, Lion::Vector& value) override;
		void FieldVector2(const Lion::char8* name, Lion::float32& x, Lion::float32& y) override;
		void FieldAsset(const Lion::char8* name, std::string& path) override;
		void FieldChoice(const Lion::char8* name, std::string& value, const std::vector<std::string>& options) override;
		void FieldEntity(const Lion::char8* name, Lion::EntityReference& value, const std::string& component) override;
		bool BeginList(const Lion::char8* name, Lion::int32& count) override;
		void EndList() override;

		bool DrewAnything() const { return mDrew; }

	private:
		EditorLayer& mEditor;
		std::string mTypeName;
		bool mDrew = false;
		std::string mLabel;

		// A list element is named "List[2]" so edits find it; the Inspector shows it as "Element 2".
		const Lion::char8* Label(const Lion::char8* name);
	};

	// Entity clipboard: copy the selection, paste a new entity from the clipboard, or do both at
	// once (duplicate). The new entity is appended to the scene and becomes the selection.
	void CopyEntity();
	void CutEntity();
	void PasteEntity();
	void DuplicateEntity();

	// Creates an entity: under 'parent' when there is one, at 'position' when there is one (which is how
	// the viewport creates one where the mouse is). It becomes the selection, ready to be named.
	Lion::Reference<Lion::Entity> CreateEntity(Lion::Entity* parent = nullptr, const Lion::Vector* position = nullptr);

	// Creates an organizational folder entity (no components, identity transform).
	void CreateFolder();

	// The entity commands shared by the Hierarchy's context menu and the viewport's: they are the same
	// menu, so they are the same code — one of them showing up in two places is not two menus.
	// The entity context menu, shared by the Hierarchy and the viewport. 'inViewport' drops what makes no
	// sense over the scene: a folder organizes the Hierarchy, and the clipboard is a Hierarchy operation.
	void DrawEntityMenuItems(const Lion::Reference<Lion::Entity>& target, const Lion::Vector* position, bool inViewport = false);

	// Shortcut/keybinding helpers.
	void InitShortcuts();                                  // Sets defaults, then loads overrides from disk.
	void ResetShortcutsToDefault();                        // Assigns the built-in default bindings.
	void LoadShortcuts();                                  // Overrides binds from the on-disk config, if present.
	void SaveShortcuts() const;                            // Persists the current binds to disk.
	bool IsShortcutPressed(ShortcutAction action) const;   // True when the bound combo was pressed this frame.
	std::string KeybindToString(const Keybind& bind) const;
	std::string ShortcutText(ShortcutAction action) const;  // What a menu shows next to the action, if anything.

	// Play mode: StartPlay snapshots the edited scene and re-awakes it (creating physics bodies) so
	// the simulation runs; StopPlay restores the snapshot, returning to the edited state. Both keep
	// the current selection by index (the entity list round-trips in order).
	void StartPlay();
	void StopPlay();
	void TogglePause();

	// Play/Stop/Collider controls drawn as an overlay on top of the viewport image.
	void DrawViewportToolbar(const ImVec2& imageMin, const ImVec2& imageSize);

	// Selection is stored by index across a scene rebuild (serialize/deserialize round-trip).
	int SelectedEntityIndex() const;
	void SelectEntityByIndex(int index);
};
