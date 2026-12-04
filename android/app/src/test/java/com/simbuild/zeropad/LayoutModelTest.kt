package com.simbuild.zeropad

import java.io.File
import java.nio.file.Files
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Assert.fail
import org.junit.Test

/** Layout rules, editor model, library and JSON, all without a phone or any UI classes. */
class LayoutModelTest {
    private fun def() = DefaultLayout.create()
    private fun inside(c: PadControl) =
        c.x >= 0f && c.y >= 0f && c.x + c.w <= LayoutRules.CANVAS_W + 1e-3f && c.y + c.h <= LayoutRules.CANVAS_H + 1e-3f

    // ---- default layout / catalogue ----
    @Test fun defaultLayoutHasEveryControlInsideTheCanvas() {
        val l = def()
        assertEquals(ControlCatalog.all.map { it.id }, l.controls.map { it.id })
        l.controls.forEach { assertTrue("${it.id} inside", inside(it)); assertFalse(LayoutRules.isOffCanvas(it)) }
    }

    @Test fun defaultLayoutIsAlreadyValid() {
        assertEquals(def(), LayoutRules.sanitize(def()))
    }

    // ---- snapping / clamping ----
    @Test fun snapRoundsToGridAndZeroDisablesIt() {
        assertEquals(20f, LayoutRules.snap(17f, 10f), 0f)
        assertEquals(15f, LayoutRules.snap(13f, 5f), 0f)
        assertEquals(17.3f, LayoutRules.snap(17.3f, 0f), 0f)
    }

    @Test fun moveFarOffCanvasIsClampedBack() {
        val a = def().control("A")!!
        val m = LayoutRules.moveTo(a, 5000f, 5000f, 0f)
        assertEquals(LayoutRules.CANVAS_W - a.w, m.x, 1e-3f)
        assertEquals(LayoutRules.CANVAS_H - a.h, m.y, 1e-3f)
        val n = LayoutRules.moveTo(a, -300f, -1f, 0f)
        assertEquals(0f, n.x, 0f); assertEquals(0f, n.y, 0f)
    }

    @Test fun resizeKeepsControlInsideAndWithinLimits() {
        val lt = def().control("LT")!!
        val big = LayoutRules.resize(lt, 9999f, 9999f, 0f)
        assertTrue(inside(big))
        assertEquals(LayoutRules.MAX_SIZE, big.w, 0f)
        val tiny = LayoutRules.resize(lt, 1f, 1f, 0f)
        assertEquals(LayoutRules.MIN_SIZE, tiny.w, 0f); assertEquals(LayoutRules.MIN_SIZE, tiny.h, 0f)
    }

    @Test fun circlesStaySquare() {
        val a = def().control("A")!!
        val r = LayoutRules.resize(a, 120f, 60f, 0f)
        assertEquals(r.w, r.h, 0f)
        assertEquals(120f, r.w, 0f)
        val s = LayoutRules.resize(def().control("LS")!!, null, 300f, 0f)
        assertEquals(s.w, s.h, 0f)
        assertTrue(inside(s))
    }

    @Test fun growingAtTheEdgePushesThePositionIn() {
        val rs = def().control("RS")!!                      // right/bottom edge of the canvas
        val r = LayoutRules.resize(rs, 300f, null, 0f)
        assertTrue(inside(r))
        assertEquals(300f, r.w, 0f)
    }

    @Test fun brokenNumbersFallBackToDefaultAndOffCanvasIsDetected() {
        val broken = def().control("B")!!.copy(x = Float.NaN, y = Float.POSITIVE_INFINITY, w = Float.NaN, h = -5f)
        assertTrue(LayoutRules.isOffCanvas(broken))
        val fixed = LayoutRules.sanitize(broken)
        assertFalse(LayoutRules.isOffCanvas(fixed))
        assertEquals(def().control("B")!!.w, fixed.w, 0f)
    }

    @Test fun labelAndOpacityAndColourAreSanitised() {
        val a = def().control("A")!!
        assertEquals("A", LayoutRules.sanitize(a.copy(label = "   ")).label)               // empty -> default label
        assertEquals("ABCDEF", LayoutRules.sanitize(a.copy(label = "ABCDEFGHI")).label)    // max 6
        assertEquals(LayoutRules.MIN_OPACITY, LayoutRules.sanitize(a.copy(opacity = 0f)).opacity, 0f)
        assertEquals(1f, LayoutRules.sanitize(a.copy(opacity = 7f)).opacity, 0f)
        assertEquals(1f, LayoutRules.sanitize(a.copy(opacity = Float.NaN)).opacity, 0f)
        assertEquals(0x112233, LayoutRules.sanitize(a.copy(color = 0x7F112233)).color)
    }

    @Test fun colourParsing() {
        assertEquals(0xFF8800, LayoutRules.parseColor("#ff8800"))
        assertEquals(0x00AAFF, LayoutRules.parseColor(" 00AAFF "))
        assertNull(LayoutRules.parseColor("#12345"))
        assertNull(LayoutRules.parseColor("#GGGGGG"))
        assertEquals("#00AAFF", LayoutRules.formatColor(0x00AAFF))
    }

    @Test fun alignmentGuideFindsNearEdge() {
        val d = def()
        val a = d.control("A")!!.copy(x = 903f)
        val gx = LayoutRules.alignGuideX(a, d.controls.filter { it.id != "A" }, 4f)
        assertNotNull(gx)
        assertNull(LayoutRules.alignGuideX(d.control("A")!!.copy(x = 333.3f), d.controls.filter { it.id != "A" }, 0.1f))
    }

    // ---- sanitising a whole layout ----
    @Test fun sanitizeLayoutRestoresMissingControlsAndRecoversOffCanvas() {
        val l = def()
        val damaged = l.copy(
            name = "  my   pad ",
            controls = l.controls.filter { it.id != "START" }.map { if (it.id == "X") it.copy(x = 9000f, y = -50f) else it }
        )
        val fixed = LayoutRules.sanitize(damaged)
        assertEquals("my pad", fixed.name)
        assertEquals(16, fixed.controls.size)
        assertNotNull(fixed.control("START"))
        fixed.controls.forEach { assertTrue(it.id, inside(it)) }
    }

    // ---- editor model: undo / redo / gestures ----
    @Test fun moveSnapsAndUndoRedoRestore() {
        val m = LayoutEditorModel(def(), gridStep = 10f)
        val before = m.layout
        m.moveTo("A", 603f, 221f)
        assertEquals(600f, m.layout.control("A")!!.x, 0f)
        assertEquals(220f, m.layout.control("A")!!.y, 0f)
        assertTrue(m.canUndo); assertTrue(m.dirty)
        m.undo()
        assertEquals(before, m.layout)
        assertTrue(m.canRedo)
        m.redo()
        assertEquals(600f, m.layout.control("A")!!.x, 0f)
    }

    @Test fun aDragIsOneUndoStep() {
        val m = LayoutEditorModel(def(), gridStep = 0f)
        val before = m.layout
        m.beginGesture()
        for (i in 1..20) m.moveBy("Y", 3f, 2f)
        m.endGesture()
        assertNotEquals(before, m.layout)
        m.undo()
        assertEquals(before, m.layout)
        assertFalse(m.canUndo)
    }

    @Test fun aTapWithoutChangeAddsNoUndoStep() {
        val m = LayoutEditorModel(def())
        m.beginGesture(); m.endGesture()
        assertFalse(m.canUndo)
        assertFalse(m.dirty)
    }

    @Test fun newEditClearsRedo() {
        val m = LayoutEditorModel(def(), gridStep = 0f)
        m.moveBy("A", 10f, 0f); m.undo()
        assertTrue(m.canRedo)
        m.moveBy("A", 0f, -10f)
        assertFalse(m.canRedo)
    }

    @Test fun historyIsBounded() {
        val h = History<Int>(limit = 3)
        for (i in 1..10) h.record(i)
        var n = 0
        var cur = 11
        while (true) { cur = h.undo(cur) ?: break; n++ }
        assertEquals(3, n)
    }

    @Test fun editorNeverLeavesAControlOffCanvasOrBroken() {
        val m = LayoutEditorModel(def(), gridStep = 5f)
        val rnd = java.util.Random(7)
        val ids = ControlCatalog.all.map { it.id }
        repeat(500) {
            val id = ids[rnd.nextInt(ids.size)]
            when (rnd.nextInt(4)) {
                0 -> m.moveTo(id, rnd.nextFloat() * 4000f - 1500f, rnd.nextFloat() * 4000f - 1500f)
                1 -> m.resize(id, rnd.nextFloat() * 1000f - 200f, rnd.nextFloat() * 1000f - 200f)
                2 -> m.setOpacity(id, rnd.nextFloat() * 4f - 1f)
                else -> m.moveTo(id, Float.NaN, Float.POSITIVE_INFINITY)
            }
            assertTrue(m.offCanvasIds.isEmpty())
        }
    }

    @Test fun startingFromADamagedLayoutRecoversIt() {
        val bad = def().let { it.copy(controls = it.controls.map { c -> c.copy(x = c.x + 5000f) }) }
        val m = LayoutEditorModel(bad)
        assertTrue(m.offCanvasIds.isEmpty())
    }

    @Test fun resetControlAndResetLayoutAreUndoable() {
        val m = LayoutEditorModel(def(), gridStep = 0f)
        m.moveTo("B", 10f, 10f); m.setColor("B", 0xFF0000); m.setLabel("B", "Go")
        m.resetControl("B")
        assertEquals(def().control("B"), m.layout.control("B"))
        m.undo()
        assertEquals("Go", m.layout.control("B")!!.label)
        m.replace(def())
        assertEquals(def().controls, m.layout.controls)
        m.undo()
        assertEquals("Go", m.layout.control("B")!!.label)
    }

    @Test fun selectionIgnoresUnknownIds() {
        val m = LayoutEditorModel(def())
        m.select("A"); assertEquals("A", m.selected?.id)
        m.select("NOPE"); assertNull(m.selected)
    }

    // ---- library ----
    @Test fun createDuplicateRenameResetDelete() {
        var lib = LayoutLibrary.initial()
        lib = lib.create("Racing")
        assertEquals(2, lib.layouts.size)
        assertEquals("Racing", lib.active.name)
        val racingId = lib.activeId
        lib = lib.update(lib.active.let { l -> LayoutEditorModel(l, 0f).also { it.moveTo("A", 600f, 300f); it.setColor("A", 0xFF0000) }.layout })
        lib = lib.duplicate(racingId)
        assertEquals("Racing copy", lib.active.name)
        assertEquals(lib.find(racingId)!!.controls, lib.active.controls)      // copy keeps customisations
        assertNotEquals(racingId, lib.activeId)
        lib = lib.rename(lib.activeId, "Racing")                               // clashes -> unique
        assertEquals("Racing 2", lib.active.name)
        lib = lib.reset(racingId)
        assertEquals(DefaultLayout.create().controls, lib.find(racingId)!!.controls)
        assertEquals("Racing", lib.find(racingId)!!.name)
        val copyId = lib.activeId
        lib = lib.delete(copyId)
        assertNull(lib.find(copyId))
        assertEquals(LayoutRules.DEFAULT_ID, lib.activeId)                      // active fell back
    }

    @Test fun defaultLayoutCannotBeDeletedButCanBeEditedAndReset() {
        var lib = LayoutLibrary.initial()
        assertEquals(lib, lib.delete(LayoutRules.DEFAULT_ID))
        lib = lib.update(LayoutEditorModel(lib.active, 0f).also { it.moveTo("X", 100f, 100f) }.layout)
        assertEquals(100f, lib.find(LayoutRules.DEFAULT_ID)!!.control("X")!!.x, 0f)
        lib = lib.reset(LayoutRules.DEFAULT_ID)
        assertEquals(DefaultLayout.create(), lib.find(LayoutRules.DEFAULT_ID))
    }

    @Test fun libraryIsCapped() {
        var lib = LayoutLibrary.initial()
        repeat(LayoutLibrary.MAX_LAYOUTS + 10) { lib = lib.create("L") }
        assertEquals(LayoutLibrary.MAX_LAYOUTS, lib.layouts.size)
        assertEquals(lib.layouts.size, lib.layouts.map { it.name.lowercase() }.toSet().size)
    }

    @Test fun repairedAddsDefaultDropsDuplicateIdsAndFixesActive() {
        val a = def().copy(id = "a", name = "Same"); val b = def().copy(id = "a", name = "Dup"); val c = def().copy(id = "c", name = "same")
        val lib = LayoutLibrary.repaired(listOf(a, b, c), "missing")
        assertEquals(listOf("default", "a", "c"), lib.layouts.map { it.id })
        assertEquals("default", lib.activeId)
        assertEquals(setOf("Default", "Same", "same 2"), lib.layouts.map { it.name }.toSet())
    }

    // ---- JSON ----
    @Test fun libraryRoundTripKeepsEverything() {
        var lib = LayoutLibrary.initial().create("Night")
        val edited = LayoutEditorModel(lib.active, 0f).also {
            it.moveTo("A", 612.5f, 301.2f); it.resize("LT", 120f, 48f); it.setLabel("A", "Jump")
            it.setColor("B", 0x33CC66); it.setOpacity("X", 0.55f); it.setVisible("Y", false)
        }.layout
        lib = lib.update(edited)
        val back = LayoutJson.parseLibrary(LayoutJson.libraryToJson(lib))
        assertEquals(lib.activeId, back.activeId)
        assertEquals(lib.layouts.map { it.id }, back.layouts.map { it.id })
        val a = back.active
        assertEquals("Night", a.name)
        assertEquals("Jump", a.control("A")!!.label)
        assertEquals(612.5f, a.control("A")!!.x, 0.06f)
        assertEquals(0x33CC66, a.control("B")!!.color)
        assertEquals(0.55f, a.control("X")!!.opacity, 0.006f)
        assertFalse(a.control("Y")!!.visible)
        assertEquals(120f, a.control("LT")!!.w, 0.06f)
        assertNull(a.control("RB")!!.color)
    }

    @Test fun exportThenImportOfOneLayout() {
        val l = LayoutEditorModel(def().copy(name = "Shared"), 0f).also { it.moveTo("START", 300f, 100f) }.layout
        val text = LayoutJson.exportLayout(l)
        assertEquals(LayoutJson.LAYOUT_FORMAT, JSONObject(text).getString("format"))
        val imported = LayoutJson.parseImport(text)
        assertEquals(1, imported.size)
        assertEquals("Shared", imported[0].name)
        assertEquals(300f, imported[0].control("START")!!.x, 0.06f)
        val lib = LayoutLibrary.initial().add(imported[0])
        assertEquals(2, lib.layouts.size)
    }

    @Test fun importingALibraryFileAddsAllLayouts() {
        val src = LayoutLibrary.initial().create("One").create("Two")
        val list = LayoutJson.parseImport(LayoutJson.libraryToJson(src))
        assertEquals(3, list.size)
    }

    @Test fun hostileOrDamagedImportsAreRepairedOrRejected() {
        val json = """{"format":"zeropad-layout","version":1,"name":"X","controls":[
            {"id":"A","x":99999,"y":-4000,"w":1e9,"h":"abc","opacity":9,"color":"zzz","label":"WAY TOO LONG"},
            {"id":"A","x":1,"y":1},
            {"id":"NOT_A_CONTROL","x":1,"y":1},
            5, null]}"""
        val l = LayoutJson.parseImport(json).single()
        assertEquals(16, l.controls.size)
        l.controls.forEach { assertTrue(it.id, inside(it)) }
        assertEquals("WAY TO", l.control("A")!!.label)
        assertNull(l.control("A")!!.color)
        assertEquals(1f, l.control("A")!!.opacity, 0f)
        for (bad in listOf("", "not json", "[]", """{"format":"other"}""", """{"format":"zeropad-layout","version":99}""", "x".repeat(LayoutJson.MAX_CHARS + 1))) {
            try { LayoutJson.parseImport(bad); fail("accepted: ${bad.take(20)}") } catch (e: LayoutJson.LayoutFormatException) { assertTrue(e.message!!.isNotBlank()) }
        }
    }

    @Test fun parseLibraryRejectsWrongFormat() {
        try { LayoutJson.parseLibrary(LayoutJson.exportLayout(def())); fail() } catch (e: LayoutJson.LayoutFormatException) { /* expected */ }
    }

    // ---- store (real files in a temp folder) ----
    @Test fun storeRoundTripAndMissingFile() {
        val dir = Files.createTempDirectory("zp").toFile()
        try {
            val store = LayoutStore(dir)
            assertEquals(LayoutLibrary.initial(), store.load())
            val lib = LayoutLibrary.initial().create("Saved")
            store.save(lib)
            assertEquals(lib, LayoutStore(dir).load())               // "restart": a new store instance reads it back
            val edited = lib.update(LayoutEditorModel(lib.active, 0f).also { it.moveTo("A", 400f, 200f) }.layout)
            store.save(edited)
            assertEquals(400f, LayoutStore(dir).load().active.control("A")!!.x, 0.06f)
            assertFalse(File(dir, "layouts.json.tmp").exists())
        } finally { dir.deleteRecursively() }
    }

    @Test fun damagedStoreFileIsKeptAsideAndFreshLibraryUsed() {
        val dir = Files.createTempDirectory("zp").toFile()
        try {
            File(dir, LayoutStore.FILE_NAME).writeText("{ this is not json")
            val store = LayoutStore(dir)
            assertEquals(LayoutLibrary.initial(), store.load())
            assertTrue(store.recoveredFromDamage)
            assertTrue(File(dir, "layouts.json.bad").readText().startsWith("{ this"))
            assertFalse(File(dir, LayoutStore.FILE_NAME).exists())
        } finally { dir.deleteRecursively() }
    }
}
