using System;
using CesiumLoader.SDK.Configuration;
using CesiumLoader.SDK.Mods;
using Core.Net;
using party.protocol;
using Tools;
using UnityEngine;

namespace NoBotMod
{
    public static class ModEntry
    {
        public static void Main()
        {
            ModBase.Run(new NoBotController());
        }
    }

    /// <summary>
    /// 把 <c>NetManager.RPC.StartGameC2S</c> 换成覆盖了 <c>StartGameC2SCall</c> 的子类：
    /// 房间界面里「补全人机」选的是「否」时把 <c>IsAddBot</c> 改成 false，选「是」时原样放行。
    /// 纯托管，不改热更包，也不需要 Harmony。
    ///
    /// 重连/RPC 管理器重建后会换成新实例，所以每秒巡检补挂一次；已经是我们的子类时直接返回。
    /// </summary>
    public sealed class NoBotController : ModBase
    {
        internal const string ConfigKey = "fillBots";

        private const double EnsureIntervalSeconds = 1.0;
        private const double UiIntervalSeconds = 0.1;

        private double _nextEnsureAt;
        private double _nextUiAt;
        private bool _logged;
        private int _uiErrorCount;
        private bool _fillBots;

        public override string Name { get { return "缺人时不补人机"; } }
        public override string Version { get { return "1.2.4"; } }
        public override string Author { get { return "TenkinMori"; } }
        public override string Description
        {
            get { return "在自定义房间里控制是否补全人机：房间界面左侧可以切换 是/否，选择会被记住。"; }
        }

        /// <summary>当前设置：是否补全人机。</summary>
        internal bool FillBots { get { return _fillBots; } }

        public override void OnInitialize()
        {
            ReadConfig();
            TryInstall();
            Log.Info("已加载，补全人机=" + (_fillBots ? "是" : "否"));
        }

        public override void OnConfigChanged()
        {
            ReadConfig();
            RoomSettingToggle.RefreshText(this);
        }

        public override void OnUpdate()
        {
            double now = Time.realtimeSinceStartup;

            if (now >= _nextEnsureAt)
            {
                _nextEnsureAt = now + EnsureIntervalSeconds;
                TryInstall();
            }

            if (now >= _nextUiAt)
            {
                _nextUiAt = now + UiIntervalSeconds;
                try
                {
                    RoomSettingToggle.Tick(this);

                    string note = RoomSettingToggle.TakePendingLog();
                    if (note != null)
                    {
                        Log.Info(note);
                    }
                }
                catch (Exception e)
                {
                    if (_uiErrorCount++ < 3)
                    {
                        Log.Warn("房间设置选项挂载失败: " + e.Message);
                    }
                }
            }
        }

        internal void SetFillBots(bool value)
        {
            if (_fillBots == value)
            {
                return;
            }

            _fillBots = value;

            ModConfig cfg = Config;
            if (cfg != null)
            {
                cfg.Set(ConfigKey, value);
                cfg.Save();
            }

            Log.Info("补全人机 = " + (value ? "是" : "否") + "（已保存）");
        }

        private void ReadConfig()
        {
            ModConfig cfg = Config;
            if (cfg == null)
            {
                _fillBots = false;
                return;
            }

            bool changed = cfg.SetDefault(ConfigKey, false, ConfigDoc.Of(
                "是否在缺人时补全人机。否 = 人不够也直接开局，不补人机；是 = 恢复游戏原本行为。房间界面左侧可以直接切换，改完自动保存。",
                "是否在缺人時補全人機。否 = 人不夠也直接開局，不補人機；是 = 恢復遊戲原本行為。房間介面左側可以直接切換。",
                "Whether to fill empty seats with bots. No = start anyway without bots; Yes = original game behaviour. Toggle it on the left of the room screen.",
                "空き枠をボットで埋めるかどうか。いいえ = ボットなしで開始、はい = ゲーム本来の動作。ルーム画面の左側で切り替えできます。"));

            if (changed)
            {
                cfg.SaveIfDirty();
            }

            _fillBots = cfg.GetBool(ConfigKey, false);
        }

        private void TryInstall()
        {
            try
            {
                NetManager net = MonoSingletonProvider<NetManager>.inst;
                if (net == null || net.RPC == null) return;
                if (net.RPC.StartGameC2S is NoBotStartGameRPC) return;

                net.RPC.StartGameC2S = new NoBotStartGameRPC(this);
                if (!_logged)
                {
                    _logged = true;
                    Log.Info("已接管 StartGameC2S：按房间界面「补全人机」设置决定是否补人机");
                }
            }
            catch (Exception e)
            {
                Log.Warn("安装失败: " + e.Message);
            }
        }
    }

    internal sealed class NoBotStartGameRPC : StartGameC2SRPC
    {
        private readonly NoBotController _owner;

        internal NoBotStartGameRPC(NoBotController owner)
        {
            _owner = owner;
        }

        public override RPCAsyncResult StartGameC2SCall(StartGameC2S req)
        {
            if (req != null && _owner != null && !_owner.FillBots)
            {
                req.IsAddBot = false;
            }

            return base.StartGameC2SCall(req);
        }
    }
}
