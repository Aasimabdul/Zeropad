package com.simbuild.zeropad

import org.json.JSONArray
import org.json.JSONException
import org.json.JSONObject

/** JSON persistence and import/export of layouts. Everything read from outside is sanitised, never trusted. */
internal object LayoutJson {
    const val VERSION = 1
    const val LAYOUT_FORMAT = "zeropad-layout"
    const val LIBRARY_FORMAT = "zeropad-layouts"
    const val MAX_CHARS = 262_144

    /** Thrown with a message that is safe to show to the person. */
    class LayoutFormatException(message: String) : Exception(message)

    private fun round1(v: Float): Double = Math.round(v * 10.0) / 10.0

    fun controlToJson(c: PadControl): JSONObject = JSONObject().apply {
        put("id", c.id)
        put("label", c.label)
        put("x", round1(c.x)); put("y", round1(c.y)); put("w", round1(c.w)); put("h", round1(c.h))
        if (c.color != null) put("color", LayoutRules.formatColor(c.color))
        put("opacity", Math.round(c.opacity * 100.0) / 100.0)
        put("visible", c.visible)
    }

    fun layoutToJson(l: PadLayout): JSONObject = JSONObject().apply {
        put("id", l.id)
        put("name", l.name)
        put("controls", JSONArray().apply { l.controls.forEach { put(controlToJson(it)) } })
    }

    /** One layout as a shareable file. */
    fun exportLayout(l: PadLayout): String = JSONObject().apply {
        put("format", LAYOUT_FORMAT); put("version", VERSION)
        put("id", l.id); put("name", l.name)
        put("controls", layoutToJson(l).getJSONArray("controls"))
    }.toString(2)

    /** The whole library, used for saving to app storage. */
    fun libraryToJson(lib: LayoutLibrary): String = JSONObject().apply {
        put("format", LIBRARY_FORMAT); put("version", VERSION)
        put("active", lib.activeId)
        put("layouts", JSONArray().apply { lib.layouts.forEach { put(layoutToJson(it)) } })
    }.toString()

    /** Reads stored data. Throws [LayoutFormatException] when it is not a valid library (caller keeps a backup and starts fresh). */
    fun parseLibrary(text: String): LayoutLibrary {
        val root = parseRoot(text)
        if (root.optString("format") != LIBRARY_FORMAT) throw LayoutFormatException("Not a ZeroPad layout library")
        checkVersion(root)
        val arr = root.optJSONArray("layouts") ?: throw LayoutFormatException("The layout list is missing")
        val layouts = (0 until arr.length()).mapNotNull { arr.optJSONObject(it)?.let(::parseLayout) }
        return LayoutLibrary.repaired(layouts, root.optString("active", "").ifEmpty { null })
    }

    /** Reads an exported file: either one layout or a whole library. Returns the layouts to add (ids are reassigned by the library). */
    fun parseImport(text: String): List<PadLayout> {
        val root = parseRoot(text)
        checkVersion(root)
        return when (root.optString("format")) {
            LAYOUT_FORMAT -> listOf(parseLayout(root))
            LIBRARY_FORMAT -> {
                val arr = root.optJSONArray("layouts") ?: throw LayoutFormatException("The layout list is missing")
                (0 until arr.length()).mapNotNull { arr.optJSONObject(it)?.let(::parseLayout) }.ifEmpty { throw LayoutFormatException("The file has no layouts") }
            }
            else -> throw LayoutFormatException("This is not a ZeroPad layout file")
        }
    }

    private fun parseRoot(text: String): JSONObject {
        if (text.length > MAX_CHARS) throw LayoutFormatException("The file is too large for a layout")
        return try { JSONObject(text) } catch (e: JSONException) { throw LayoutFormatException("The file is not valid JSON") }
    }

    private fun checkVersion(root: JSONObject) {
        if (root.optInt("version", VERSION) > VERSION) throw LayoutFormatException("This layout was made by a newer version of ZeroPad")
    }

    /** Lenient: unknown controls are dropped, missing ones come from the default, bad numbers are repaired, everything is clamped. */
    fun parseLayout(o: JSONObject): PadLayout {
        val seen = HashSet<String>()
        val parsed = ArrayList<PadControl>()
        val arr = o.optJSONArray("controls") ?: JSONArray()
        for (i in 0 until arr.length()) {
            val c = arr.optJSONObject(i) ?: continue
            val id = c.optString("id", "")
            val def = ControlCatalog.byId(id) ?: continue
            if (!seen.add(id)) continue
            parsed.add(PadControl(
                id = id,
                label = if (c.isNull("label")) def.defaultLabel else c.optString("label", def.defaultLabel),
                x = num(c, "x"), y = num(c, "y"), w = num(c, "w"), h = num(c, "h"),
                color = if (c.isNull("color")) null else LayoutRules.parseColor(c.optString("color", "")),
                opacity = c.optDouble("opacity", 1.0).toFloat(),
                visible = c.optBoolean("visible", true)
            ))
        }
        val name = if (o.isNull("name")) "" else o.optString("name", "")
        val id = if (o.isNull("id")) "" else o.optString("id", "")
        return LayoutRules.sanitize(PadLayout(id, name, parsed))
    }

    private fun num(c: JSONObject, key: String): Float = c.optDouble(key, Double.NaN).toFloat()
}
