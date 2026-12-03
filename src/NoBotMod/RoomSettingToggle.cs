using System;
using FairyGUI;
using Tools;
using UI;
using UnityEngine;

namespace NoBotMod
{
    /// <summary>
    /// 在房间等待界面的左侧设置面板 (UICom_RoomSetting) 里加一行「补全人机  是/否」。
    ///
    /// 面板一律从 <c>UIManager.inst.currentPanel</c> 拿：只有当前正在显示的房间面板才是目标，
    /// 不再到 GRoot 里到处找（界面树里可能残留着已经不可见的旧面板，挂上去就“消失”了）。
    /// 挂行时机有两条路：
    /// 1) 主路：订阅 <c>UIManager.signal.showPanel</c>（UIManager.OpenPanel 里 dispatch），
    ///    房间界面一显示就在同一帧挂上；
    /// 2) 兜底：控制器每 0.1 秒调一次 Tick，处理面板重建、从别的界面返回等情况。
    /// </summary>
    internal static class RoomSettingToggle
    {
        private const string RowName = "NoBotFillBotsRow";
        private const string Label = "补全人机";

        private static UICom_RoomSetting _panel;
        private static UIRoomSetting_Com_SetItem _row;
        private static NoBotController _owner;
        private static UISignal _hookedSignal;
        private static float _roomShownAt = -1f;

        /// <summary>最近一次挂行距离房间面板出现过了多少毫秒；-1 表示不是由面板事件触发的。</summary>
        internal static int LastCreateDelayMs { get; private set; }

        private static string _pendingLog;

        private static void Note(string message)
        {
            _pendingLog = _pendingLog == null ? message : _pendingLog + " · " + message;
        }

        /// <summary>取走一条待写入日志的消息（没有则返回 null）。</summary>
        internal static string TakePendingLog()
        {
            string message = _pendingLog;
            _pendingLog = null;
            return message;
        }

        /// <summary>控制器每 0.1 秒调用；本次调用里新建了这一行时返回 true。</summary>
        internal static bool Tick(NoBotController owner)
        {
            if (owner == null)
            {
                return false;
            }

            _owner = owner;
            EnsureHook();

            UICom_RoomSetting panel = CurrentSettingPanel();
            if (panel == null)
            {
                _panel = null;
                _row = null;
                return false;
            }

            bool usable = false;
            try
            {
                usable = _row != null
                    && ReferenceEquals(_panel, panel)
                    && ReferenceEquals(_row.parent, panel);
            }
            catch (Exception e)
            {
                Note("读取界面行状态异常: " + e.GetType().Name);
            }

            if (!usable)
            {
                Attach(panel, owner);
                return true;
            }

            Reposition(panel, _row);
            RefreshText(owner);
            return false;
        }

        /// <summary>当前正在显示的房间设置面板；不在房间界面时返回 null。</summary>
        private static UICom_RoomSetting CurrentSettingPanel()
        {
            try
            {
                if (!SimpleSingletonProvider<UIManager>.hasInstance)
                {
                    return null;
                }

                RoomWaitPanel room = SimpleSingletonProvider<UIManager>.inst.currentPanel as RoomWaitPanel;
                if (room == null)
                {
                    return null;
                }

                UIRoomWaitPanel ui = room.UIObject;
                if (ui == null)
                {
                    return null;
                }

                return ui.com_SetRoom as UICom_RoomSetting;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>把行挂到面板上，并把「距离面板出现过了多少毫秒」记进日志。</summary>
        private static void Attach(UICom_RoomSetting panel, NoBotController owner)
        {
            // 面板是复用的，重新挂之前先把之前挂的行清掉，避免出现两行
            RemoveExistingRows(panel);

            _panel = panel;
            _row = CreateRow(panel, owner);

            int delay = _roomShownAt > 0f
                ? (int)((Time.realtimeSinceStartup - _roomShownAt) * 1000f)
                : -1;
            LastCreateDelayMs = delay;

            Reposition(panel, _row);
            RefreshText(owner);

            Note("已在房间设置左侧加入「补全人机」选项"
                + (delay >= 0 ? "（面板出现后 " + delay + " ms）" : "（轮询兜底挂上）"));
        }

        internal static void RefreshText(NoBotController owner)
        {
            if (owner == null || _row == null || _row.txt_Content == null)
            {
                return;
            }

            _row.txt_Content.text = owner.FillBots ? "是" : "否";
        }

        /// <summary>订阅「面板已打开」信号，让行在面板出现的那一帧就挂上去。</summary>
        private static void EnsureHook()
        {
            if (!SimpleSingletonProvider<UIManager>.hasInstance)
            {
                return;
            }

            UISignal sig = SimpleSingletonProvider<UIManager>.inst.signal;
            if (sig == null || ReferenceEquals(sig, _hookedSignal))
            {
                return;
            }

            if (_hookedSignal != null)
            {
                try
                {
                    _hookedSignal.showPanel.RemoveListener(OnShowPanel);
                }
                catch
                {
                }
            }

            sig.showPanel.AddListener(OnShowPanel);
            _hookedSignal = sig;
            Note("已订阅 UIManager.signal.showPanel，房间界面一打开就挂行");
        }

        private static void OnShowPanel(UIPanelType panelType)
        {
            if (panelType != UIPanelType.RoomWait)
            {
                return;
            }

            _roomShownAt = Time.realtimeSinceStartup;
            if (_owner == null)
            {
                return;
            }

            try
            {
                Tick(_owner);
            }
            catch (Exception e)
            {
                Note("房间界面打开时挂行异常: " + e.Message);
            }
        }

        /// <summary>把面板上已有的同名行全部移除（面板复用/热重载时可能残留）。</summary>
        private static void RemoveExistingRows(UICom_RoomSetting panel)
        {
            if (panel == null)
            {
                return;
            }

            for (int i = panel.numChildren - 1; i >= 0; i--)
            {
                GObject child = panel.GetChildAt(i);
                if (child != null && child.name == RowName)
                {
                    panel.RemoveChild(child);
                    child.Dispose();
                }
            }
        }

        private static UIRoomSetting_Com_SetItem CreateRow(UICom_RoomSetting panel, NoBotController owner)
        {
            UIRoomSetting_Com_SetItem row = UIRoomSetting_Com_SetItem.CreateInstance();
            row.name = RowName;

            float x;
            float y;
            float width;
            ComputeLayout(panel, row, out x, out y, out width);
            row.SetSize(width, row.height);
            row.SetXY(x, y);

            row.txt_Type.text = Label;
            row.txt_Content.text = owner.FillBots ? "是" : "否";
            if (row.image_Arrow != null)
            {
                row.image_Arrow.visible = true;
            }
            if (row.btn_Explain != null)
            {
                row.btn_Explain.visible = false;
            }
            if (row.com_MapTag != null)
            {
                row.com_MapTag.visible = false;
            }

            row.btn_Click.onClick.Set((EventCallback0)delegate
            {
                owner.SetFillBots(!owner.FillBots);
                RefreshText(owner);
            });

            panel.AddChild(row);
            return row;
        }

        /// <summary>跟着官方设置列表走：左边对齐第一行、纵向排在最后一行下面。</summary>
        private static void Reposition(UICom_RoomSetting panel, UIRoomSetting_Com_SetItem row)
        {
            if (panel == null || row == null || row.parent != panel)
            {
                return;
            }

            float x;
            float y;
            float width;
            ComputeLayout(panel, row, out x, out y, out width);
            if (Math.Abs(row.x - x) > 0.5f || Math.Abs(row.y - y) > 0.5f || Math.Abs(row.width - width) > 0.5f)
            {
                row.SetSize(width, row.height);
                row.SetXY(x, y);
            }
        }

        private static void ComputeLayout(UICom_RoomSetting panel, UIRoomSetting_Com_SetItem row, out float x, out float y, out float width)
        {
            GList list = panel.list_Setting;
            x = 0f;
            y = 0f;
            width = row.width;

            if (list == null)
            {
                x = panel.txt_RoomId != null ? panel.txt_RoomId.x : 0f;
                y = panel.height - row.height - 20f;
                return;
            }

            x = list.x;
            width = list.width > 0f ? list.width : row.width;
            y = list.y + list.height + 10f;

            int count = list.numChildren;
            if (count > 0)
            {
                GObject first = list.GetChildAt(0);
                GObject last = list.GetChildAt(count - 1);
                x = list.x + first.x;
                width = first.width > 0f ? first.width : width;
                y = list.y + last.y + last.height + 10f;
            }

            float maxY = panel.height - row.height - 12f;
            if (maxY > 0f && y > maxY)
            {
                y = maxY;
            }
        }
    }
}
