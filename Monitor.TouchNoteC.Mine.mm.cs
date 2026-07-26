#pragma warning disable CS0626
using Manager;
using NoteFeatureSupport;

namespace Monitor
{
    public class patch_TouchNoteC : TouchNoteC
    {
        public extern void orig_Initialize(NoteData note);

        public void Initialize(NoteData note)
        {
            var isConcreteNote = GetType() == typeof(TouchNoteC);
            if (isConcreteNote)
                MineRuntime.PrepareRuntime(this);

            orig_Initialize(note);

            if (isConcreteNote)
            {
                MineRuntime.BindRuntime(this, note, MonitorId, NoteIndex);
                MineRuntime.ApplyVisual(this, MineRuntime.IsMine(this), ExObj);
                if (ForceYellowRuntime.IsForceYellow(note))
                {
                    SetEach(true);
                    EachFlag = note.isEach;
                }
            }
        }
    }
}
