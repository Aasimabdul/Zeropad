package com.simbuild.zeropad

/** Bounded undo/redo over immutable snapshots. Plain Kotlin, no UI types. */
internal class History<T>(private val limit: Int = 100) {
    private val undoStack = ArrayDeque<T>()
    private val redoStack = ArrayDeque<T>()
    val canUndo: Boolean get() = undoStack.isNotEmpty()
    val canRedo: Boolean get() = redoStack.isNotEmpty()

    /** Remember [before] as the state to return to. A new edit invalidates redo. Identical consecutive states are not stored twice. */
    fun record(before: T) {
        if (undoStack.lastOrNull() == before) return
        undoStack.addLast(before)
        while (undoStack.size > limit) undoStack.removeFirst()
        redoStack.clear()
    }

    fun undo(current: T): T? {
        val previous = undoStack.removeLastOrNull() ?: return null
        redoStack.addLast(current)
        return previous
    }

    fun redo(current: T): T? {
        val next = redoStack.removeLastOrNull() ?: return null
        undoStack.addLast(current)
        return next
    }

    fun clear() { undoStack.clear(); redoStack.clear() }
}

/**
 * The state behind the layout editor: the layout being edited, the selection, snapping and undo/redo.
 * All edits go through [LayoutRules], so a control can never end up outside the canvas or with a broken size.
 * A drag or a slider is one undo step: call [beginGesture] when it starts and [endGesture] when it ends.
 */
internal class LayoutEditorModel(start: PadLayout, var gridStep: Float = 10f) {
    var layout: PadLayout = LayoutRules.sanitize(start)
        private set
    var selectedId: String? = null
        private set
    /** True when the layout differs from what was last saved. */
    var dirty: Boolean = false
        private set
    private val history = History<PadLayout>()
    private var inGesture = false
    private var gestureStart: PadLayout? = null

    val canUndo: Boolean get() = history.canUndo
    val canRedo: Boolean get() = history.canRedo
    val selected: PadControl? get() = selectedId?.let { layout.control(it) }
    /** Ids of controls that are partly or completely outside the canvas (or have broken numbers). Normally empty. */
    val offCanvasIds: List<String> get() = layout.controls.filter { LayoutRules.isOffCanvas(it) }.map { it.id }

    fun select(id: String?) { selectedId = if (id != null && layout.control(id) != null) id else null }

    /** The undo step is only stored once something really changes, so a plain tap on a control adds none. */
    fun beginGesture() { if (!inGesture) { inGesture = true; gestureStart = layout } }
    fun endGesture() { inGesture = false; gestureStart = null }

    private fun change(next: PadLayout) {
        if (next == layout) return
        if (inGesture) {
            gestureStart?.let { history.record(it); gestureStart = null }
        } else {
            history.record(layout)
        }
        layout = next
        dirty = true
    }

    private fun edit(id: String, f: (PadControl) -> PadControl) {
        val c = layout.control(id) ?: return
        change(layout.withControl(LayoutRules.sanitize(f(c))))
    }

    fun moveTo(id: String, x: Float, y: Float) = edit(id) { LayoutRules.moveTo(it, x, y, gridStep) }
    fun moveBy(id: String, dx: Float, dy: Float) = edit(id) { LayoutRules.moveTo(it, it.x + dx, it.y + dy, gridStep) }
    fun resize(id: String, w: Float?, h: Float?) = edit(id) { LayoutRules.resize(it, w, h, gridStep) }
    fun setLabel(id: String, label: String) = edit(id) { it.copy(label = label) }
    fun setColor(id: String, rgb: Int?) = edit(id) { it.copy(color = rgb) }
    fun setOpacity(id: String, opacity: Float) = edit(id) { it.copy(opacity = opacity) }
    fun setVisible(id: String, visible: Boolean) = edit(id) { it.copy(visible = visible) }

    /** Restores one control to the built-in position, size and look. */
    fun resetControl(id: String) { DefaultLayout.control(id)?.let { d -> edit(id) { d } } }

    /** Brings every control back inside the canvas (and repairs broken values). */
    fun recoverAll() = change(LayoutRules.sanitize(layout))

    /** Replaces the whole layout (e.g. "reset layout"). Undoable. */
    fun replace(next: PadLayout) { change(LayoutRules.sanitize(next)); selectedId = selectedId?.takeIf { layout.control(it) != null } }

    fun undo() { history.undo(layout)?.let { layout = it; dirty = true } }
    fun redo() { history.redo(layout)?.let { layout = it; dirty = true } }

    fun markSaved() { dirty = false }
}
