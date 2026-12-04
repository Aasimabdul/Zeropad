package com.simbuild.zeropad

/**
 * The set of saved layouts plus which one is active. Immutable: every operation returns a new library.
 * Invariants: never empty, the built-in "default" layout always exists (it can be edited and reset but not deleted),
 * ids and names are unique, the active id always points at an existing layout.
 */
internal data class LayoutLibrary(val layouts: List<PadLayout>, val activeId: String) {
    val active: PadLayout get() = layouts.firstOrNull { it.id == activeId } ?: layouts.first()

    fun find(id: String): PadLayout? = layouts.firstOrNull { it.id == id }

    /** Replaces the layout with the same id (e.g. after editing). Unknown ids are ignored. */
    fun update(layout: PadLayout): LayoutLibrary {
        val clean = LayoutRules.sanitize(layout)
        if (find(clean.id) == null) return this
        return copy(layouts = layouts.map { if (it.id == clean.id) clean.copy(name = uniqueName(clean.name, clean.id)) else it })
    }

    /** Adds a new layout from the default arrangement, makes it active. */
    fun create(name: String): LayoutLibrary = add(DefaultLayout.create().copy(name = name))

    /** Copies a layout (name "X copy") and makes the copy active. */
    fun duplicate(id: String): LayoutLibrary {
        val src = find(id) ?: return this
        return add(src.copy(name = src.name + " copy"))
    }

    fun rename(id: String, name: String): LayoutLibrary {
        val src = find(id) ?: return this
        return update(src.copy(name = LayoutRules.cleanName(name)))
    }

    /** Puts a layout back to the built-in arrangement; its id and name stay. */
    fun reset(id: String): LayoutLibrary {
        val src = find(id) ?: return this
        return update(DefaultLayout.create().copy(id = src.id, name = src.name))
    }

    fun delete(id: String): LayoutLibrary {
        if (id == LayoutRules.DEFAULT_ID || find(id) == null) return this
        val rest = layouts.filter { it.id != id }
        return copy(layouts = rest, activeId = if (activeId == id) LayoutRules.DEFAULT_ID else activeId)
    }

    fun setActive(id: String): LayoutLibrary = if (find(id) != null) copy(activeId = id) else this

    /** Adds [layout] under a fresh id and a unique name, makes it active. Refuses beyond [MAX_LAYOUTS]. */
    fun add(layout: PadLayout): LayoutLibrary {
        if (layouts.size >= MAX_LAYOUTS) return this
        val id = newId()
        val clean = LayoutRules.sanitize(layout.copy(id = id))
        return copy(layouts = layouts + clean.copy(name = uniqueName(clean.name, id)), activeId = id)
    }

    fun uniqueName(base: String, exceptId: String? = null): String {
        val taken = layouts.filter { it.id != exceptId }.map { it.name.lowercase() }.toSet()
        val clean = LayoutRules.cleanName(base)
        if (clean.lowercase() !in taken) return clean
        var n = 2
        while ("$clean $n".lowercase() in taken) n++
        return "$clean $n"
    }

    private fun newId(): String {
        var n = 1
        while (layouts.any { it.id == "layout-$n" }) n++
        return "layout-$n"
    }

    companion object {
        const val MAX_LAYOUTS = 50
        fun initial(): LayoutLibrary = LayoutLibrary(listOf(DefaultLayout.create()), LayoutRules.DEFAULT_ID)

        /** Makes any list of layouts a valid library (adds the default if missing, drops duplicate ids, makes names unique). */
        fun repaired(layouts: List<PadLayout>, activeId: String?): LayoutLibrary {
            val seen = HashSet<String>()
            val unique = layouts.filter { it.id.isNotBlank() && seen.add(it.id) }
            val default = unique.firstOrNull { it.id == LayoutRules.DEFAULT_ID } ?: DefaultLayout.create()
            val ordered = listOf(default) + unique.filter { it.id != LayoutRules.DEFAULT_ID }.take(MAX_LAYOUTS - 1)
            val result = ArrayList<PadLayout>()
            for (l in ordered) {
                val clean = LayoutRules.sanitize(l)
                val taken = result.map { it.name.lowercase() }.toSet()
                var name = clean.name
                var n = 2
                while (name.lowercase() in taken) { name = "${clean.name} $n"; n++ }
                result.add(clean.copy(name = name))
            }
            val active = if (activeId != null && result.any { it.id == activeId }) activeId else LayoutRules.DEFAULT_ID
            return LayoutLibrary(result, active)
        }
    }
}
