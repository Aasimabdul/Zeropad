package com.simbuild.zeropad

import java.io.File
import java.io.IOException
import java.nio.charset.StandardCharsets
import java.nio.file.AtomicMoveNotSupportedException
import java.nio.file.Files
import java.nio.file.StandardCopyOption

/**
 * Keeps the layout library in one JSON file inside [dir] (the app's private storage).
 * Saving writes a temporary file first and then swaps it in, so a crash mid-save cannot destroy the old file.
 * A file that cannot be read is kept aside as `layouts.json.bad` (never silently deleted) and a fresh library is used.
 * Plain java.io, so it is unit-tested on the JVM.
 */
internal class LayoutStore(private val dir: File) {
    private val file = File(dir, FILE_NAME)

    /** Set when the last [load] had to set a damaged file aside. */
    var recoveredFromDamage: Boolean = false
        private set

    fun load(): LayoutLibrary {
        recoveredFromDamage = false
        if (!file.isFile) return LayoutLibrary.initial()
        return try {
            val bytes = file.readBytes()
            if (bytes.size > LayoutJson.MAX_CHARS * 4) throw LayoutJson.LayoutFormatException("The saved layouts file is too large")
            LayoutJson.parseLibrary(String(bytes, StandardCharsets.UTF_8))
        } catch (e: LayoutJson.LayoutFormatException) {
            setAsideDamaged()
            LayoutLibrary.initial()
        } catch (e: IOException) {
            setAsideDamaged()
            LayoutLibrary.initial()
        }
    }

    /** Writes the library. Throws [IOException] if the storage is full or unavailable (the caller shows that to the person). */
    @Throws(IOException::class)
    fun save(library: LayoutLibrary) {
        if (!dir.isDirectory && !dir.mkdirs()) throw IOException("Cannot create the storage folder")
        val tmp = File(dir, "$FILE_NAME.tmp")
        tmp.writeBytes(LayoutJson.libraryToJson(library).toByteArray(StandardCharsets.UTF_8))
        try {
            Files.move(tmp.toPath(), file.toPath(), StandardCopyOption.REPLACE_EXISTING, StandardCopyOption.ATOMIC_MOVE)
        } catch (e: AtomicMoveNotSupportedException) {
            Files.move(tmp.toPath(), file.toPath(), StandardCopyOption.REPLACE_EXISTING)
        }
    }

    private fun setAsideDamaged() {
        recoveredFromDamage = true
        val bad = File(dir, "$FILE_NAME.bad")
        try {
            Files.move(file.toPath(), bad.toPath(), StandardCopyOption.REPLACE_EXISTING)
        } catch (e: IOException) {
            recoveredFromDamage = true   // the old file stays where it is; the next save replaces it
        }
    }

    companion object { const val FILE_NAME = "layouts.json" }
}
