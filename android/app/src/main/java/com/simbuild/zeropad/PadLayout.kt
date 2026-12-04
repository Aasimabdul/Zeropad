package com.simbuild.zeropad

import kotlin.math.min
import kotlin.math.roundToInt

/** How a control is drawn and how it may be resized. The behaviour (which input it sends) is fixed by its id. */
internal enum class ControlKind(val square: Boolean) {
    /** Round press button (D-pad and A/B/X/Y). Always a circle. */
    ROUND(true),
    /** Rounded-rectangle press button (shoulders, triggers, Start/Select). Width and height are independent. */
    PILL(false),
    /** Analog thumb stick. Always a circle. */
    STICK(true)
}

/** One fixed entry of the control catalogue: the id is the protocol input it drives. */
internal data class ControlDef(val id: String, val kind: ControlKind, val defaultLabel: String)

/**
 * One control of a layout. Position and size are in virtual canvas units (see [LayoutRules.CANVAS_W]);
 * [x]/[y] is the top-left corner. [color] is the idle fill as 0xRRGGBB (null = follow the theme).
 * Only appearance and placement are customisable: which input a control sends is fixed by [id].
 */
internal data class PadControl(
    val id: String,
    val label: String,
    val x: Float,
    val y: Float,
    val w: Float,
    val h: Float,
    val color: Int? = null,
    val opacity: Float = 1f,
    val visible: Boolean = true
) {
    val kind: ControlKind get() = ControlCatalog.byId(id)?.kind ?: ControlKind.PILL
}

internal data class PadLayout(val id: String, val name: String, val controls: List<PadControl>) {
    fun control(controlId: String): PadControl? = controls.firstOrNull { it.id == controlId }
    fun withControl(updated: PadControl): PadLayout = copy(controls = controls.map { if (it.id == updated.id) updated else it })
}

/** The controls the app really has (all of them already send input over the protocol). */
internal object ControlCatalog {
    val all: List<ControlDef> = listOf(
        ControlDef("LT", ControlKind.PILL, "LT"), ControlDef("LB", ControlKind.PILL, "LB"),
        ControlDef("SELECT", ControlKind.PILL, "SELECT"), ControlDef("START", ControlKind.PILL, "START"),
        ControlDef("RB", ControlKind.PILL, "RB"), ControlDef("RT", ControlKind.PILL, "RT"),
        ControlDef("LS", ControlKind.STICK, ""), ControlDef("RS", ControlKind.STICK, ""),
        ControlDef("UP", ControlKind.ROUND, "▲"), ControlDef("LEFT", ControlKind.ROUND, "◀"),
        ControlDef("RIGHT", ControlKind.ROUND, "▶"), ControlDef("DOWN", ControlKind.ROUND, "▼"),
        ControlDef("Y", ControlKind.ROUND, "Y"), ControlDef("X", ControlKind.ROUND, "X"),
        ControlDef("B", ControlKind.ROUND, "B"), ControlDef("A", ControlKind.ROUND, "A")
    )
    private val index = all.associateBy { it.id }
    fun byId(id: String): ControlDef? = index[id]
}

/** Placement rules, clamping, snapping and sanitising. Plain Kotlin: unit-tested on the JVM, no UI classes. */
internal object LayoutRules {
    const val CANVAS_W = 1000f
    const val CANVAS_H = 450f
    const val MIN_SIZE = 40f
    const val MAX_SIZE = 450f
    const val MIN_OPACITY = 0.2f
    const val MAX_LABEL = 6
    const val DEFAULT_ID = "default"
    const val DEFAULT_NAME = "Default"
    val GRID_STEPS = listOf(0f, 5f, 10f, 25f)

    /** Rounds [v] to the nearest multiple of [grid]; a grid of 0 (or less) means snapping is off. */
    fun snap(v: Float, grid: Float): Float = if (grid <= 0f || !v.isFinite()) v else (v / grid).roundToInt() * grid

    /** True if any part of the control lies outside the canvas, or a number is broken. */
    fun isOffCanvas(c: PadControl): Boolean =
        !(c.x.isFinite() && c.y.isFinite() && c.w.isFinite() && c.h.isFinite()) ||
            c.x < 0f || c.y < 0f || c.x + c.w > CANVAS_W || c.y + c.h > CANVAS_H

    /**
     * Returns a copy that is fully valid: finite numbers (broken ones fall back to the default layout's value),
     * size within limits (square kinds stay square), the whole control inside the canvas, opacity and label in range.
     */
    fun sanitize(c: PadControl): PadControl {
        val def = ControlCatalog.byId(c.id)
        val fallback = DefaultLayout.control(c.id)
        val kind = def?.kind ?: ControlKind.PILL
        var w = if (c.w.isFinite()) c.w else fallback?.w ?: 80f
        var h = if (c.h.isFinite()) c.h else fallback?.h ?: 60f
        if (kind.square) { h = w }                       // circles: the width decides
        w = w.coerceIn(MIN_SIZE, min(MAX_SIZE, CANVAS_W))
        h = h.coerceIn(MIN_SIZE, min(MAX_SIZE, CANVAS_H))
        if (kind.square) { val s = min(w, h); w = s; h = s }
        val x = (if (c.x.isFinite()) c.x else fallback?.x ?: 0f).coerceIn(0f, CANVAS_W - w)
        val y = (if (c.y.isFinite()) c.y else fallback?.y ?: 0f).coerceIn(0f, CANVAS_H - h)
        val label = c.label.trim().take(MAX_LABEL).ifEmpty { def?.defaultLabel ?: "" }
        val opacity = if (c.opacity.isFinite()) c.opacity.coerceIn(MIN_OPACITY, 1f) else 1f
        return c.copy(label = label, x = x, y = y, w = w, h = h, color = c.color?.and(0xFFFFFF), opacity = opacity)
    }

    /** Moves the control's top-left corner to ([x], [y]), snapped to [grid] and kept inside the canvas. */
    fun moveTo(c: PadControl, x: Float, y: Float, grid: Float): PadControl =
        sanitize(c.copy(x = snap(x, grid), y = snap(y, grid)))

    /** Resizes with the given size (null keeps that side). Square kinds use whichever side was given. */
    fun resize(c: PadControl, w: Float?, h: Float?, grid: Float): PadControl {
        val kind = c.kind
        val nw: Float; val nh: Float
        if (kind.square) { val s = snap(w ?: h ?: c.w, grid); nw = s; nh = s }
        else { nw = snap(w ?: c.w, grid); nh = snap(h ?: c.h, grid) }
        return sanitize(c.copy(w = nw, h = nh))
    }

    /** Fixes every control of a layout: brings off-canvas controls back, repairs broken values, restores missing controls. */
    fun sanitize(layout: PadLayout): PadLayout {
        val byId = layout.controls.associateBy { it.id }
        val controls = ControlCatalog.all.map { def ->
            sanitize(byId[def.id] ?: DefaultLayout.control(def.id)!!)
        }
        return layout.copy(name = cleanName(layout.name), controls = controls)
    }

    fun cleanName(name: String): String = name.trim().replace(Regex("\\s+"), " ").take(32).ifEmpty { "Layout" }

    /** Black or white text, whichever reads better on [rgb]. */
    fun textOn(rgb: Int): Int {
        val r = (rgb shr 16) and 0xFF; val g = (rgb shr 8) and 0xFF; val b = rgb and 0xFF
        return if (0.299 * r + 0.587 * g + 0.114 * b > 150) 0x111111 else 0xFFFFFF
    }

    /** Parses "#RRGGBB" / "RRGGBB" (case-insensitive); null when it is not a valid colour. */
    fun parseColor(text: String): Int? {
        val t = text.trim().removePrefix("#")
        if (t.length != 6 || !t.all { it in '0'..'9' || it in 'a'..'f' || it in 'A'..'F' }) return null
        return t.toInt(16)
    }

    fun formatColor(rgb: Int): String = String.format(java.util.Locale.ROOT, "#%06X", rgb and 0xFFFFFF)

    /** Overlap helper for the editor's guides: nearest edge/centre of another control within [threshold] units. */
    fun alignGuideX(moving: PadControl, others: List<PadControl>, threshold: Float): Float? =
        nearest(listOf(moving.x, moving.x + moving.w / 2, moving.x + moving.w),
            others.filter { it.visible }.flatMap { listOf(it.x, it.x + it.w / 2, it.x + it.w) }, threshold)

    fun alignGuideY(moving: PadControl, others: List<PadControl>, threshold: Float): Float? =
        nearest(listOf(moving.y, moving.y + moving.h / 2, moving.y + moving.h),
            others.filter { it.visible }.flatMap { listOf(it.y, it.y + it.h / 2, it.y + it.h) }, threshold)

    private fun nearest(mine: List<Float>, theirs: List<Float>, threshold: Float): Float? {
        var best: Float? = null
        var bestDist = threshold
        for (m in mine) for (t in theirs) {
            val d = kotlin.math.abs(m - t)
            if (d <= bestDist) { bestDist = d; best = t }
        }
        return best
    }
}

/** The built-in layout: the arrangement ZeroPad shipped with, expressed in canvas units. */
internal object DefaultLayout {
    private val controls: List<PadControl> = run {
        fun pill(id: String, x: Float, w: Float) = PadControl(id, ControlCatalog.byId(id)!!.defaultLabel, x, 5f, w, 55f)
        fun round(id: String, x: Float, y: Float, s: Float) = PadControl(id, ControlCatalog.byId(id)!!.defaultLabel, x, y, s, s)
        val dx = 250f; val dy = 215f; val cell = 75f      // D-pad block
        val ax = 525f                                      // A/B/X/Y block
        listOf(
            pill("LT", 10f, 85f), pill("LB", 105f, 85f),
            pill("SELECT", 385f, 105f), pill("START", 510f, 105f),
            pill("RB", 810f, 85f), pill("RT", 905f, 85f),
            round("LS", 10f, 215f, 230f), round("RS", 760f, 215f, 230f),
            round("UP", dx + cell, dy, cell), round("LEFT", dx, dy + cell, cell),
            round("RIGHT", dx + 2 * cell, dy + cell, cell), round("DOWN", dx + cell, dy + 2 * cell, cell),
            round("Y", ax + cell, dy, cell), round("X", ax, dy + cell, cell),
            round("B", ax + 2 * cell, dy + cell, cell), round("A", ax + cell, dy + 2 * cell, cell)
        )
    }

    fun control(id: String): PadControl? = controls.firstOrNull { it.id == id }

    fun create(): PadLayout = PadLayout(LayoutRules.DEFAULT_ID, LayoutRules.DEFAULT_NAME, controls)
}
