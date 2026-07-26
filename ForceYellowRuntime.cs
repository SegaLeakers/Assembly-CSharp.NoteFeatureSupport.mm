using Manager;

namespace NoteFeatureSupport
{
    internal static class ForceYellowRuntime
    {
        internal static NoteData FindNote(int monitorId, int noteIndex)
        {
            try
            {
                var notes = NotesManager.Instance(monitorId).getReader().GetNoteList();
                if (notes != null && noteIndex >= 0 && noteIndex < notes.Count)
                {
                    var indexed = notes[noteIndex];
                    if (indexed != null && indexed.indexNote == noteIndex)
                        return indexed;
                }

                if (notes != null)
                {
                    for (var i = 0; i < notes.Count; i++)
                    {
                        var note = notes[i];
                        if (note != null && note.indexNote == noteIndex)
                            return note;
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        internal static bool IsForceYellow(NoteData note)
        {
            return note != null && ((patch_NoteData)(object)note).isForceYellow;
        }

        internal static bool IsForceYellowMovingStar(NoteData note)
        {
            return note != null && ((patch_NoteData)(object)note).isForceYellowMovingStar;
        }

        internal static bool HasAny(NoteData note)
        {
            return IsForceYellow(note) || IsForceYellowMovingStar(note);
        }
    }
}
