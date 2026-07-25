namespace NoteFeatureSupport
{
    internal enum MineResultSource
    {
        None,
        Live,
        ForcedTimeout,
        NaturalFinish,
        Ghost,
        Generated
    }

    internal enum MineCompletionSource
    {
        None,
        Automatic,
        Player
    }

    internal static class MinePolicyCore
    {
        internal static bool ShouldConvert(bool isMine, MineResultSource source, bool targetMatches)
        {
            if (!isMine || !targetMatches)
                return false;

            return source == MineResultSource.Live
                || source == MineResultSource.ForcedTimeout
                || source == MineResultSource.NaturalFinish;
        }

        internal static int ResolveTiming(
            MineResultSource resultSource,
            MineCompletionSource completionSource,
            bool playerTriggered,
            int timing,
            int tooLate,
            int critical)
        {
            if (resultSource == MineResultSource.Live)
            {
                return !playerTriggered && completionSource == MineCompletionSource.Automatic
                    ? critical
                    : tooLate;
            }

            if (resultSource == MineResultSource.ForcedTimeout
                || resultSource == MineResultSource.NaturalFinish)
            {
                return tooLate;
            }

            return timing;
        }

        internal static bool ShouldEmitLiveMiss(
            MineResultSource resultSource,
            MineCompletionSource completionSource,
            bool playerTriggered,
            int timing,
            int tooLate)
        {
            return resultSource == MineResultSource.Live
                && timing == tooLate
                && (playerTriggered || completionSource == MineCompletionSource.Player);
        }
    }
}
