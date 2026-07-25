// Monitor.Game.GameCtrl — 按 NoteFeatureSupport.Setting 补足原版物件池。
#pragma warning disable CS0626
#pragma warning disable CS0649

using System.Collections.Generic;
using MAI2.Util;
using Manager;
using NoteFeatureSupport;
using MonoMod;
using UnityEngine;

namespace Monitor.Game
{
    [MonoModPatch("global::Monitor.Game.GameCtrl")]
    internal class MineGameCtrlPoolPatch
    {
        private GameObject _tapListParent;
        private GameObject _holdListParent;
        private GameObject _breakHoldListParent;
        private GameObject _starListParent;
        private GameObject _breakStarListParent;
        private GameObject _breakListParent;
        private GameObject _touchListParent;
        private GameObject _touchCTapListParent;
        private GameObject _touchHoldListParent;
        private GameObject _touchCHoldListParent;
        private GameObject _barGuideListParent;
        private GameObject _slideListParent;
        private GameObject _fanSlideListParent;
        private GameObject _guideListParent;
        private GameObject _slideJudgeListParent;

        private List<TapNote> _tapObjectList;
        private List<HoldNote> _holdObjectList;
        private List<BreakHoldNote> _breakHoldObjectList;
        private List<StarNote> _starObjectList;
        private List<BreakStarNote> _breakStarObjectList;
        private List<BreakNote> _breakObjectList;
        private List<TouchNoteB> _touchBObjectList;
        private List<TouchNoteC> _touchCTapObjectList;
        private List<TouchHoldC> _touchBHoldObjectList;
        private List<TouchHoldC> _touchCHoldObjectList;
        private List<SlideRoot> _slideObjectList;
        private List<SlideFan> _fanSlideObjectList;
        private List<SlideJudge> _judgeSlideObjectList;
        private List<SpriteRenderer> _arrowObjectList;
        private List<BreakSlide> _breakArrowObjectList;
        private List<NoteGuide> _guideObjectList;
        private List<BarGuide> _barGuideObjectList;

        protected int monitorIndex;

        public extern void orig_CreateNotePool();

        public void CreateNotePool()
        {
            orig_CreateNotePool();
            var capacities = ObjectPoolCapacityRuntime.Resolve(monitorIndex);

            while (_tapObjectList.Count < capacities.Tap)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.Tap, _tapListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _tapListParent.transform;
                _tapObjectList.Add(item);
            }

            while (_holdObjectList.Count < capacities.Hold)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.Hold, _holdListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _holdListParent.transform;
                _holdObjectList.Add(item);
            }

            while (_breakHoldObjectList.Count < capacities.BreakHold)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.BreakHold, _breakHoldListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _holdListParent.transform;
                _breakHoldObjectList.Add(item);
            }

            while (_starObjectList.Count < capacities.Star)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.Star, _starListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _starListParent.transform;
                _starObjectList.Add(item);
            }

            while (_breakStarObjectList.Count < capacities.BreakStar)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.BreakStar, _breakStarListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _breakStarListParent.transform;
                _breakStarObjectList.Add(item);
            }

            while (_breakObjectList.Count < capacities.Break)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.Break, _breakListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _breakListParent.transform;
                _breakObjectList.Add(item);
            }

            while (_touchBObjectList.Count < capacities.TouchB)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.TouchTapB, _touchListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _touchListParent.transform;
                _touchBObjectList.Add(item);
            }

            while (_touchBHoldObjectList.Count < capacities.TouchBHold)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.TouchHoldC, _touchHoldListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _touchHoldListParent.transform;
                _touchBHoldObjectList.Add(item);
            }

            while (_touchCTapObjectList.Count < capacities.TouchCTap)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.TouchTapC, _touchCTapListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _touchCTapListParent.transform;
                _touchCTapObjectList.Add(item);
            }

            while (_touchCHoldObjectList.Count < capacities.TouchCHold)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.TouchHoldC, _touchCHoldListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _touchCHoldListParent.transform;
                _touchCHoldObjectList.Add(item);
            }

            while (_slideObjectList.Count < capacities.Slide)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.Slide, _slideListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _slideListParent.transform;
                _slideObjectList.Add(item);
            }

            while (_fanSlideObjectList.Count < capacities.FanSlide)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.SlideFan, _fanSlideListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _fanSlideListParent.transform;
                _fanSlideObjectList.Add(item);
            }

            while (_judgeSlideObjectList.Count < capacities.SlideJudge)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.SlideJudge, _slideJudgeListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _slideJudgeListParent.transform;
                item.SetOption(Singleton<GamePlayManager>.Instance.GetGameScore(monitorIndex).UserOption.DispJudge);
                _judgeSlideObjectList.Add(item);
            }

            while (_arrowObjectList.Count < capacities.Arrow)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.Arrow, _slideListParent.transform);
                item.gameObject.SetActive(false);
                _arrowObjectList.Add(item);
            }

            while (_breakArrowObjectList.Count < capacities.BreakArrow)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.BreakArrow, _slideListParent.transform);
                item.gameObject.SetActive(false);
                _breakArrowObjectList.Add(item);
            }

            while (_guideObjectList.Count < capacities.Guide)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.Guide, _guideListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _guideListParent.transform;
                _guideObjectList.Add(item);
            }

            while (_barGuideObjectList.Count < capacities.BarGuide)
            {
                var item = Object.Instantiate(GameNotePrefabContainer.BarGuide, _barGuideListParent.transform);
                item.gameObject.SetActive(false);
                item.ParentTransform = _barGuideListParent.transform;
                _barGuideObjectList.Add(item);
            }

            PatchLog.WriteLine(
                $"[Pool] initialized tap={_tapObjectList.Count}, hold={_holdObjectList.Count}, breakHold={_breakHoldObjectList.Count}, " +
                $"star={_starObjectList.Count}, breakStar={_breakStarObjectList.Count}, break={_breakObjectList.Count}, " +
                $"touchB={_touchBObjectList.Count}, touchCTap={_touchCTapObjectList.Count}, " +
                $"touchBHold={_touchBHoldObjectList.Count}, touchCHold={_touchCHoldObjectList.Count}, " +
                $"slide={_slideObjectList.Count}, fanSlide={_fanSlideObjectList.Count}, slideJudge={_judgeSlideObjectList.Count}, " +
                $"arrow={_arrowObjectList.Count}, breakArrow={_breakArrowObjectList.Count}, " +
                $"guide={_guideObjectList.Count}, barGuide={_barGuideObjectList.Count}");
        }
    }
}
