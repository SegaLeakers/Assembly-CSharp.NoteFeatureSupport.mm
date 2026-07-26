#pragma warning disable CS0626
using Manager;
using NoteFeatureSupport;

namespace Monitor
{
    public class patch_StarNote : StarNote
    {
        public extern void orig_Initialize(NoteData note);

        public void Initialize(NoteData note)
        {
            MineRuntime.PrepareRuntime(this);
            orig_Initialize(note);
            MineRuntime.BindRuntime(this, note, MonitorId, NoteIndex);
            MineRuntime.ApplyVisual(this, MineRuntime.IsMine(this), ExObj);
            if (ForceYellowRuntime.IsForceYellow(note))
            {
                SetEach(true, MultiSlide);
                EachFlag = note.isEach;
            }
        }

        public extern void orig_Execute();

        public void Execute()
        {
            orig_Execute();
            if (MineRuntime.IsMine(this))
                MineRuntime.ApplyVisual(this, true);
        }
    }
}
