using System;
using System.Collections.Generic;
using Godot;
using CrimsonReliquary.Logic;

namespace CrimsonReliquary;

/// <summary>
///     Bilingual (Simplified Chinese / English) localization catalog for the 3D
///     Match-3 Roguelike demo. Language selection persists across saves via Origo's
///     <c>SystemBlackboard</c>.
/// </summary>
public static class Match3Loc
{
    public const string LangZh = "zh";
    public const string LangEn = "en";

    /// <summary>
    ///     Default UI language: English on WebAssembly (no host CJK system fonts),
    ///     Simplified Chinese on desktop builds.
    /// </summary>
    public static string DefaultLanguage => OS.HasFeature("web") ? LangEn : LangZh;

    private static readonly Dictionary<string, (string Zh, string En)> _ui = new(StringComparer.Ordinal)
    {
        ["title"] = ("猩红圣匣 · CRIMSON RELIQUARY", "CRIMSON RELIQUARY"),
        ["subtitle"] = ("3D 哥特三消肉鸽防线  •  Powered by Origo", "3D Gothic Match-3 Horde Roguelike  •  Powered by Origo"),
        ["menu.start"] = ("开始新冒险", "Start New Run"),
        ["menu.continue"] = ("继续上次进度", "Continue Last Run"),
        ["menu.load"] = ("读取存档", "Load Save"),
        ["menu.resume"] = ("返回游戏", "Resume Run"),
        ["menu.quit"] = ("退出游戏", "Quit Game"),
        ["menu.lang"] = ("语言：简体中文 (切换 English)", "Language: English (Switch 中文)"),
        ["menu.diff.normal"] = ("难度：普通模式（休闲三消）", "Difficulty: Normal (Casual Match-3)"),
        ["menu.diff.bloodmoon"] = ("难度：血月进阶（高难构筑）", "Difficulty: Blood Moon (Tactical)"),
        ["menu.prop.start"] = ("开始新游戏", "NEW RUN"),
        ["menu.prop.resume"] = ("继续当前对局", "RESUME"),
        ["menu.prop.continue"] = ("继续", "CONTINUE"),
        ["menu.prop.continue_empty"] = ("继续（暂无存档）", "CONTINUE (NO SAVE)"),
        ["menu.prop.load"] = ("读档", "LOAD"),
        ["menu.prop.asc_silver"] = ("切换难度 (A0)", "DIFFICULTY (A0)"),
        ["menu.prop.asc_blood"] = ("切换难度 (A{0})", "DIFFICULTY (A{0})"),
        ["menu.prop.lang"] = ("切换语言", "LANGUAGE"),
        ["menu.prop.quit"] = ("退出", "QUIT"),
        ["menu.scroll.1"] = ("存档槽 1", "SLOT 1"),
        ["menu.scroll.2"] = ("存档槽 2", "SLOT 2"),
        ["menu.scroll.3"] = ("存档槽 3", "SLOT 3"),
        ["menu.scroll.unsealed"] = ("空存档", "Empty"),
        ["menu.whisper.idle"] = ("点击桌面物件开始游戏、读档、继续或切换语言", "Click desk items to start a new run, load/continue, or switch language"),
        ["menu.whisper.start"] = ("【开始新游戏】掀开猩红天鹅绒桌布，开启一局新的猎魔征程", "[NEW RUN] Lift the velvet shroud to start a new run"),
        ["menu.whisper.resume"] = ("【继续当前对局】无缝返回正在进行中的对局", "[RESUME] Return seamlessly to your active run"),
        ["menu.whisper.continue"] = ("【继续】直接读取最近一次自动或手动存档", "[CONTINUE] Resume your most recent save immediately"),
        ["menu.whisper.continue_empty"] = ("【继续】当前暂无可用存档，请先开始一局新游戏", "[CONTINUE] No saved run yet — start a new run first"),
        ["menu.whisper.load"] = ("【读档】展开 3 个存档槽位（左键读取 · 右键删除）", "[LOAD] Open the 3 save slots (Left-Click Load · Right-Click Delete)"),
        ["menu.whisper.asc"] = ("【切换难度 A{0} · {1}】{2}（左键/滚轮 +1 · 右键 -1）", "[DIFFICULTY A{0} · {1}] {2} (L-Click/Wheel +1 · R-Click -1)"),
        ["menu.codex.btn"] = ("❖ 切换难度 (A{0}/5)", "❖ Difficulty (A{0}/5)"),
        ["menu.codex.title"] = ("血月进阶难度 (A0–A5)", "BLOOD MOON ASCENSION (A0–A5)"),
        ["menu.codex.sub"] = ("通关当前进阶后解锁下一档难度 · 每档效果逐级叠加", "Clear the current tier to unlock the next · All unlocked modifiers stack"),
        ["menu.codex.cleared"] = ("✦ 已通关", "✦ CLEARED"),
        ["menu.codex.active"] = ("◆ 已激活", "◆ ACTIVE"),
        ["menu.codex.selected"] = ("★ 当前选中", "★ SELECTED"),
        ["menu.codex.close"] = ("关闭", "Close"),
        ["menu.codex.highest"] = ("最高已通关：A{0}", "Highest Cleared: A{0}"),
        ["menu.codex.none_cleared"] = ("尚未通关", "Not Cleared Yet"),
        ["menu.whisper.lang"] = ("【切换语言】在简体中文与 English 之间即时切换", "[LANGUAGE] Toggle interface language between English and 简体中文"),
        ["menu.whisper.quit"] = ("【退出】关闭游戏", "[QUIT] Exit the game"),
        ["menu.whisper.scroll_load"] = ("【左键读取】解开「{0}」封蜡立即继续征程（右键点击可销毁该卷轴）", "[LEFT-CLICK LOAD] Break the wax seal on {0} to resume seamlessly (Right-Click to delete)"),
        ["menu.whisper.scroll_empty"] = ("【空白羊皮卷】{0} 尚无封存记录", "[BLANK PARCHMENT] {0} holds no sealed record yet"),
        ["menu.whisper.scrolls_open"] = ("点击展开的封蜡卷轴载入猎魔存档 — 再次点击左侧卷轴匣收起", "Click an unfurled wax-sealed scroll to load a save — click the scroll rack to close"),
        ["hud.ascension"] = ("【血蚀 A{0}】", "[A{0}]"),
        ["menu.codex.locked"] = ("未解锁 · 需通关 A{0}", "Locked · Clear A{0}"),
        ["menu.orrery_unlocked_banner"] = ("✦ 血月星盘已降临 · 点击桌面星盘可切换难度 (A0 – A{0}) ✦", "✦ Eclipse Orrery Unlocked · Click the Orrery on the desk to switch difficulty (A0 – A{0}) ✦"),
        ["settlement.victory_title"] = ("黎明破晓 · 狩猎凯旋", "DAWN BREAKS · VICTORY"),
        ["settlement.defeat_title"] = ("血月吞噬 · 圣坛失守", "BLOOD MOON FALLS · DEFEAT"),
        ["settlement.victory_sub"] = ("德古拉伯爵已灰飞烟灭，血月诅咒在黎明中退散。", "Lord Dracula is vanquished and the Blood Moon recedes at dawn."),
        ["settlement.defeat_sub"] = ("魔潮冲破了圣银结界，猩红圣匣暂归沉寂。", "The night horde breached the silver ward and silenced the reliquary."),
        ["settlement.score_label"] = ("最终得分", "FINAL SCORE"),
        ["settlement.talents_header"] = ("✦ 本局天赋脉络 ✦", "✦ ACQUIRED TALENT LINEAGE ✦"),
        ["settlement.perks_header"] = ("专属专长", "STANDALONE PERKS"),
        ["settlement.stats_header"] = ("✦ 狩猎战绩 ✦", "✦ HUNT CHRONICLE ✦"),
        ["settlement.stat_kills"] = ("击杀魔物", "Monsters Slain"),
        ["settlement.stat_gold"] = ("累计金币", "Gold Earned"),
        ["settlement.stat_xp"] = ("累计经验", "XP Earned"),
        ["settlement.stat_level"] = ("最终等级", "Final Level"),
        ["settlement.stat_combo"] = ("最高连击", "Best Combo"),
        ["settlement.stat_stage"] = ("抵达关卡", "Stage Reached"),
        ["settlement.stat_ascension"] = ("血蚀难度", "Ascension"),
        ["settlement.stat_talents"] = ("天赋总数", "Talents Claimed"),
        ["settlement.return_menu"] = ("返回主菜单", "Return to Main Menu"),
        ["settlement.unlocked_orrery"] = ("✦ 首次凯旋！血月星盘已觉醒，返回主菜单即可调整进阶难度 (A1 已解锁) ✦", "✦ First Victory! The Eclipse Orrery awaits on the Main Menu (A1 Unlocked) ✦"),
        ["settlement.unlocked_asc"] = ("✦ 新难度已解锁：血蚀进阶 A{0} ✦", "✦ New Difficulty Unlocked: Ascension A{0} ✦"),
        ["settlement.no_talents"] = ("尚未铭刻递进天赋路线", "No tiered talent lines acquired yet"),
        ["shop.wax_sealed"] = ("◆ 血蜡封印 +{0}g", "◆ Wax Seal +{0}g"),
        ["draft.shared_reroll"] = ("↻ 共享刷新 ({0})", "↻ Shared ({0})"),
        ["menu.back"] = ("返回主菜单", "Back"),
        ["hud.score"] = ("得分", "SCORE"),
        ["hud.combo"] = ("连击", "COMBO"),
        ["hud.wave"] = ("波次", "WAVE"),
        ["hud.kills"] = ("击杀", "KILLS"),
        ["hud.augments"] = ("强化", "AUGMENTS"),
        ["hud.next"] = ("下次三选一", "Next"),
        ["hud.new_run"] = ("新局", "New Run"),
        ["hud.auto_save"] = ("快速存档", "Auto Save"),
        ["hud.pause"] = ("⏸ 暂停", "⏸ Pause"),
        ["hud.resume"] = ("▶ 继续", "▶ Resume"),
        ["hud.menu"] = ("主菜单", "Menu"),
        ["pause.title"] = ("战局已暂停", "HUNT PAUSED"),
        ["pause.sub"] = ("棋盘与血月战场均已静止（按 P / Esc 继续）", "Board and battlefield are paused (Press P / Esc to resume)"),
        ["pause.resume"] = ("▶ 继续战斗", "▶ Resume Hunt"),
        ["pause.menu"] = ("返回主菜单", "Return to Menu"),
        ["hud.save"] = ("存档", "Save"),
        ["hud.load"] = ("读档", "Load"),
        ["hud.del"] = ("删", "Del"),
        ["hud.empty"] = ("(空)", "(empty)"),
        ["hud.skills_hint"] = ("❖ 主动圣器槽 · 待天赋解锁", "❖ Active Relic Slot · Unlock via Talents"),
        ["hud.slots"] = ("存档", "Saves"),
        ["hud.sfx_on"] = ("♪ 音效", "♪ SFX"),
        ["hud.sfx_off"] = ("✕ 静音", "✕ Mute"),
        ["hud.fullscreen"] = ("全屏", "Full"),
        ["hud.windowed"] = ("窗口", "Win"),
        ["pause.bgm_on"] = ("♪ 音乐：开", "♪ Music: On"),
        ["pause.bgm_off"] = ("✕ 音乐：关", "✕ Music: Off"),
        ["hud.autocast_on"] = ("⚡自动\n已开启", "⚡AUTO\nON"),
        ["hud.autocast_off"] = ("✋手动\n右键放", "✋MANUAL\nR-CLICK"),
        ["hud.ready"] = ("就绪", "READY"),
        ["hud.aiming"] = ("瞄准中...", "AIMING..."),
        ["hud.aim_banner"] = ("正在瞄准 [{0}]：点击棋盘任意宝石释放（右键 / Esc 取消）", "AIMING [{0}]: Click any gem on the board (Right-Click / Esc to cancel)"),
        ["draft.header"] = ("升级天赋 · 抉择", "LEVEL UP — CHOOSE A TALENT"),
        ["draft.subtitle"] = ("汲取经验晋升 · 点亮递进天赋或专属专长", "Level up to advance tiered talents or claim unique perks"),
        ["draft.select"] = ("铭刻天赋", "CLAIM TALENT"),
        ["draft.slot_reroll"] = ("↻ 本槽刷新 ({0})", "↻ Slot ({0})"),
        ["draft.slot_used"] = ("已刷新", "Used"),
        ["hud.stage"] = ("关卡", "STAGE"),
        ["hud.sanctum"] = ("圣坛", "SHIELD"),
        ["hud.gold"] = ("金币", "GOLD"),
        ["shop.title"] = ("血月教堂黑市", "BLOOD-MOON BLACK MARKET"),
        ["shop.controls_hint"] = ("左键购买圣物  •  右键锁定货位", "Left-Click Buy  •  Right-Click Lock"),
        ["shop.reward"] = ("第 {0} 关凯旋！本关收益 +{5}g（基础 +{1} • 三消 +{2} • 无伤 +{3} • 利息 +{4}）", "Stage {0} Cleared! Earned +{5}g (Base +{1} • Score +{2} • No-Hit +{3} • Interest +{4})"),
        ["shop.buy"] = ("购买 {0}g", "Buy {0}g"),
        ["shop.sold"] = ("已售罄", "SOLD"),
        ["shop.lock"] = ("锁定", "Lock"),
        ["shop.locked"] = ("已锁定", "Locked"),
        ["shop.reroll"] = ("↻ 刷新货架 ({0}g)", "↻ Reroll Shop ({0}g)"),
        ["shop.reroll_free"] = ("↻ 免费刷新 ({0})", "↻ Free Reroll ({0})"),
        ["shop.next_stage"] = ("出发：下一关 →", "Next Stage →"),
        ["shop.evolve"] = ("血月锻造（免费）：{0} → ❖ {1}", "Blood-Moon Forge (FREE): {0} → ❖ {1}"),
        ["shop.pair_hint"] = ("★ 进阶强化", "★ TIER UP!"),
        ["shop.sec.weapons"] = ("核心天赋 I", "CORE PAGES I"),
        ["shop.sec.relic"] = ("核心天赋 II", "CORE PAGES II"),
        ["shop.sec.merc"] = ("名牌天赋页", "TALENT PAGES"),
        ["shop.sec.supply"] = ("珍稀与补给", "RARE & SUPPLY"),
        ["shop.kind.weapon"] = ("武器", "WEAPON"),
        ["shop.kind.accessory"] = ("圣物", "RELIC"),
        ["shop.kind.merc"] = ("佣兵", "MERC"),
        ["shop.kind.heal"] = ("补给", "ELIXIR"),
        ["shop.kind.scroll"] = ("卷轴", "SCROLL"),
        ["shop.elixir.name"] = ("圣银疗愈圣水", "Sanctum Healing Elixir"),
        ["shop.elixir.desc"] = ("恢复 1 点圣坛耐久（仅受伤时刷新）", "Restores +1 Sanctum Shield (only when injured)"),
        ["shop.scroll.name"] = ("天赋契约卷轴", "Talent Contract Scroll"),
        ["shop.scroll.desc"] = ("立即开启一次额外升级天赋抉择", "Opens an extra Talent Level-Up draft"),
        ["shop.roster"] = ("已获天赋", "TALENTS"),
        ["shop.mercs_hint"] = ("点击佣兵调整环阵方位：", "Click mercenary to rotate formation:"),
        ["wing.top"] = ("北阵", "North"),
        ["wing.mid"] = ("中阵", "East"),
        ["wing.bot"] = ("南阵", "South"),
        ["rarity.silver"] = ("白银", "SILVER"),
        ["rarity.gold"] = ("黄金", "GOLD"),
        ["rarity.prismatic"] = ("棱彩", "PRISMATIC"),
        ["gameover.title"] = ("圣坛失守", "FALLEN TO THE NIGHT"),
        ["gameover.sub"] = ("血族军团突破了猎人的银质结界！", "The Blood Moon legion breached your silver ward!"),
        ["gameover.summary"] = ("得分：{0}  •  击杀：{1}\n波次：{2}  •  强化：{3}  •  最高连击：x{4}", "Score: {0}  •  Kills: {1}\nWave: {2}  •  Augments: {3}  •  Best Combo: x{4}"),
        ["gameover.retry"] = ("再来一局", "Try Again"),
        ["gameover.load"] = ("读取最近存档", "Load Last Save"),
        ["summary.copy"] = ("复制战报", "Copy Build"),
        ["summary.copied"] = ("已复制!", "Copied!"),
        ["summary.weapons"] = ("武器", "Weapons"),
        ["summary.augments_none"] = ("无", "None"),
        ["onboard.step1"] = ("引导 1/3：点击或拖拽交换相邻宝石三消，即可驱动猎魔人向右侧魔物潮开火", "Tip 1/3: Click or drag adjacent gems to match 3+ and fire volleys at the horde"),
        ["onboard.step2"] = ("引导 2/3：四连或 L/T 消除可锻造直线激光、范围炸弹与彩虹球！", "Tip 2/3: Match 4+ or L/T shapes to forge Line, Bomb, and Color Bomb specials!"),
        ["onboard.step3"] = ("引导 3/3：击杀魔物吸收经验升级三选一，黑市直接购买名牌天赋页冲刺5阶超武！", "Tip 3/3: Absorb XP crystals to level up & buy Named Talent Pages in the Shop!"),
        ["onboard.dismiss"] = ("知道了", "Got it"),
        ["menu.callout.begin"] = ("✦ 点击猩红布幔 · 开启圣匣 ✦", "✦ CLICK THE CRIMSON SHROUD TO BEGIN ✦"),
        ["hud.build"] = ("天赋树", "Talents"),
        ["build.title"] = ("统一天赋树与本局主题池 (Tab)", "UNIFIED TALENT TREE & THEME POOL (Tab)"),
        ["build.weapons"] = ("本局激活主题与递进路线", "ACTIVE THEMES & TIERED LINES"),
        ["build.relics_mercs"] = ("已获取专属专长与本局禁用", "UNIQUE PERKS & BANNED THEMES"),
        ["build.augments"] = ("本局禁用主题（血蜡封印）", "BANNED THEMES THIS RUN"),
        ["build.gem_legend"] = ("点亮低阶天赋解锁高阶，升至满阶自动触发超武进化与全编圣堂佣兵！", "Unlock higher tiers sequentially — reaching Lv.5 auto-evolves Super-Weapons & full Vanguard squad!"),
        ["prep.title"] = ("本局血月主题筹备", "PRE-RUN THEME PREPARATION"),
        ["prep.sub"] = ("本局激活 5 核心 + 4 辅助主题（共 94 个天赋节点），其余 5 个主题已血蜡封印", "5 Core + 4 Support Themes active (94 nodes) · 5 Themes wax-sealed for this run"),
        ["prep.active_core"] = ("激活核心主题 (5/8)", "ACTIVE CORE THEMES (5/8)"),
        ["prep.active_support"] = ("激活辅助主题 (4/6)", "ACTIVE SUPPORT THEMES (4/6)"),
        ["prep.banned"] = ("本局禁用主题 (5 血蜡封印)", "BANNED THIS RUN (5 WAX-SEALED)"),
        ["prep.reroll"] = ("↻ 免费重掷禁用表 (1)", "↻ Reroll Ban Table (1 Free)"),
        ["prep.reroll_done"] = ("已使用重掷", "Reroll Used"),
        ["prep.daily_locked"] = ("每日挑战固定主题池", "Daily Ban Table Fixed"),
        ["prep.begin"] = ("启程狩猎 →", "Begin Hunt →"),
        ["prep.home_tag"] = ("★ 职业本命", "★ CLASS HOME"),
        ["prep.ban_tag"] = ("✕ 本局禁用", "✕ BANNED"),
        ["build.evolves_with"] = ("进化配对：{0} ({1})", "Evolves w/ {0} ({1})"),
        ["build.owned"] = ("已拥有", "OWNED"),
        ["build.needed"] = ("待获取", "NEEDED"),
        ["build.evolved_tag"] = ("★ 已进化超武", "★ EVOLVED"),
        ["build.close"] = ("关闭 (Tab / Esc)", "Close (Tab / Esc)"),
        ["shop.synergy_ready"] = ("★ 进阶", "★ TIER+"),
        ["boss.ritual.banner"] = ("首领血祭咏唱！消除高亮第 {0} 行宝石以打断施法！ ({1:0.0}s)", "BOSS BLOOD RITUAL! Match in glowing Row {0} to INTERRUPT! ({1:0.0}s)"),
        ["boss.ritual.interrupted"] = ("✦ 咏唱打断！首领眩晕 3.2s 并受到重创！", "✦ RITUAL SHATTERED! BOSS STUNNED & VULNERABLE!"),
        ["boss.ritual.failed"] = ("血祭完成！该行宝石已被诅咒封印！", "BLOOD RITUAL COMPLETED — GEMS CURSED!"),
        ["pause.vol_master"] = ("主音量", "Master"),
        ["pause.vol_sfx"] = ("音效音量", "SFX"),
        ["pause.vol_bgm"] = ("配乐音量", "Music"),
        ["menu.class.title"] = ("初始猎人流派", "STARTER HUNTER"),
        ["menu.daily.off"] = ("每日挑战：关", "Daily Run: OFF"),
        ["menu.daily.on"] = ("每日挑战：{0}", "DAILY: {0}"),
        ["menu.feats.badge"] = ("成就 {0}/{1}", "Feats {0}/{1}"),
        ["feat.unlocked"] = ("✦ 成就解锁：{0}", "✦ FEAT UNLOCKED: {0}"),
        ["hud.boss"] = ("【首领降临】", "[BOSS]"),
        ["hud.endless"] = ("无尽", "ENDLESS"),
        ["victory.title"] = ("黎明破晓 · 通关胜利！", "DAWN BREAKS — VICTORY!"),
        ["victory.sub"] = ("你击败了血月三章大领主，守护了圣坛！（已完成全部 9 关）", "You vanquished all 3 Chapter Lords and cleared all 9 stages!"),
        ["victory.endless"] = ("进入血月无尽模式", "Enter Endless Mode"),
        ["victory.replay"] = ("再来一局", "Play Again")
    };

    private static readonly Dictionary<string, (string NameZh, string DescZh)> _arsenalZh = new(StringComparer.Ordinal)
    {
        ["silver_crossbow"] = ("猎魔银弩", "双发银弩穿透最近两敌 • 进化配【银箭袋】"),
        ["silver_crossbow.evo"] = ("血月暴雨连弩", "【超武】穿透银光齐射并击退"),
        ["holy_water"] = ("圣水燃烧瓶", "砸向最密怪群 • 减速灼烧"),
        ["holy_water.evo"] = ("炼狱圣焰地毯", "【超武】大范围蓝金圣火焚烧"),
        ["whirl_blade"] = ("旋风银刃", "环绕切割贴身怪 • 配【齿轮】"),
        ["whirl_blade.evo"] = ("永动斩首双镰", "【超武】大范围血银双镰环切"),
        ["storm_staff"] = ("天罚雷杖", "跨屏连锁闪电 • 配【雷徽】"),
        ["storm_staff.evo"] = ("苍穹审判雷狱", "【超武】多目标天雷并净化锁块"),
        ["blood_scythe"] = ("血族吸血刃", "锁定精英斩杀 • 配【圣杯】"),
        ["blood_scythe.evo"] = ("德古拉噬魂剑阵", "【超武】斩杀精英并回复护盾"),
        ["sanctum_hammer"] = ("圣殿重锤", "360°震地击飞周围怪群"),
        ["sanctum_hammer.evo"] = ("震地裂穹圣锤", "【超武】超大范围击飞并减速"),
        ["plague_censer"] = ("瘟疫香炉", "向怪群投掷剧毒疫雾持续灼蚀"),
        ["plague_censer.evo"] = ("灾疫大圣炉", "【超武】剧毒新星引爆全群并蔓延疫毒"),
        ["requiem_bell"] = ("镇魂丧钟", "共鸣声波震荡击退全场魔物"),
        ["requiem_bell.evo"] = ("午夜绝响", "【超武】双重绝响震碎护盾并减速全场"),
        ["longinus_spear"] = ("朗基努斯圣枪", "【神兵】穿透全场的弑神光矛"),
        ["eclipse_watch"] = ("血月日食怀表", "【神兵】全局减速与周期时停"),
        ["silver_quiver"] = ("穿甲银箭袋", "武器增伤 • 进化【银弩】"),
        ["alchemy_tar"] = ("炼金焦油壶", "范围减速 • 进化【圣水瓶】"),
        ["clockwork_gear"] = ("发条齿轮", "佣兵加速 • 进化【旋风刃】"),
        ["lightning_crest"] = ("避雷圣徽", "暴击提升 • 进化【雷杖】"),
        ["crimson_chalice"] = ("猩红圣杯", "护盾上限 • 进化【吸血刃】"),
        ["forged_anvil"] = ("重铸铁砧", "强化击退 • 进化【重锤】"),
        ["merc_paladin"] = ("圣殿盾卫", "黄玉联动 • 圣坛震地击退"),
        ["merc_crossbow"] = ("教会弩手", "蓝宝联动 • 三连银弩齐射"),
        ["merc_nun"] = ("驱魔修女", "翡翠联动 • 圣水减速净化"),
        ["merc_whip"] = ("狂热鞭手", "红宝联动 • 血银长鞭割草")
    };

    private static readonly (string NameZh, string DescZh)[] _ascensionZh =
    [
        ("银月守望", "标准 9 关银月巡猎（5 点圣坛护盾），充裕的三消构筑节奏。"),
        ("暗潮初涌", "精英提前混入怪潮；诅咒锁块上限 +2（第 2 关起预锁 2 格）；魔物生命与移速提升。"),
        ("黑市血税", "圣坛护盾降至 4 点；黑市涨价 15%（刷新 6g）；精英获得 78% 击退抗性与霸体减伤。"),
        ("双重咒封", "诅咒锁块升至 2 层封印；关卡中降下血石障碍（击碎 +3g / -1.5s 冷却）；共享天赋刷新。"),
        ("血月狂怒", "敌人闯入内圈加速 +28%；精英携带 4 色宝石护盾；黑市随机 1 格血蜡封印（+4g 启封）。"),
        ("终焉血蚀", "章节首领 55% 血触发二阶段狂暴；第 9 关双领主终局试炼；过关不再自动免费回血。")
    ];

    /// <summary>Gets localized (Name, Summary) for Blood-Moon Ascension tier <paramref name="level" /> (0..15).</summary>
    public static (string Name, string Summary) TrAscension(string lang, int level)
    {
        var idx = Match3Balance.ClampAscension(level);
        var def = Match3Balance.AllAscensionTiers[idx];
        if (string.Equals(lang, LangEn, StringComparison.OrdinalIgnoreCase))
            return (def.NameEn, def.SummaryEn);
        return _ascensionZh[idx];
    }

    /// <summary>Gets localized (Name, Description) for a weapon, accessory, or mercenary.</summary>
    public static (string Name, string Description) TrArsenal(string lang, string id, string fallbackName, string fallbackDesc, bool evolved = false)
    {
        if (string.Equals(lang, LangEn, StringComparison.OrdinalIgnoreCase))
            return (fallbackName, fallbackDesc);

        var key = evolved ? $"{id}.evo" : id;
        if (_arsenalZh.TryGetValue(key, out var zh))
            return zh;
        if (_arsenalZh.TryGetValue(id, out var baseZh))
            return baseZh;
        return (fallbackName, fallbackDesc);
    }

    /// <summary>Gets the localized UI string for <paramref name="key" />.</summary>
    public static string Tr(string lang, string key)
    {
        if (!_ui.TryGetValue(key, out var pair))
            return key;
        var text = string.Equals(lang, LangEn, StringComparison.OrdinalIgnoreCase) ? pair.En : pair.Zh;
        return FormatForPlatform(text);
    }

    /// <summary>
    ///     Replaces only rare ornamental symbols unsupported by DejaVuSans on WebAssembly,
    ///     while preserving crisp geometric glyphs (◆ ◇ ■ □ ★ → ▸ ▾) natively supported by our bundled font.
    /// </summary>
    public static string FormatForPlatform(string text)
    {
        if (string.IsNullOrEmpty(text) || !OS.HasFeature("web"))
            return text;

        return text
            .Replace("❖ ", string.Empty, StringComparison.Ordinal)
            .Replace("❖", "✦", StringComparison.Ordinal)
            .Replace("⚜ ", string.Empty, StringComparison.Ordinal)
            .Replace("⚜", string.Empty, StringComparison.Ordinal)
            .Replace("⚡", string.Empty, StringComparison.Ordinal)
            .Replace("✋", string.Empty, StringComparison.Ordinal)
            .Replace("⏸ ", "|| ", StringComparison.Ordinal)
            .Replace("⏸", "||", StringComparison.Ordinal)
            .Replace("⬢", "◆", StringComparison.Ordinal);
    }

    /// <summary>Gets localized rarity label.</summary>
    public static string TrRarity(string lang, AugmentRarity rarity) => rarity switch
    {
        AugmentRarity.Prismatic => Tr(lang, "rarity.prismatic"),
        AugmentRarity.Gold => Tr(lang, "rarity.gold"),
        _ => Tr(lang, "rarity.silver")
    };

    /// <summary>Gets localized (Name, Description, ChainBadge) for a Talent / Augment node.</summary>
    public static (string Name, string Description, string? ChainBadge) TrAugment(string lang, AugmentDefinition def)
    {
        ArgumentNullException.ThrowIfNull(def);
        var node = TalentCatalog.FindNode(def.Id);
        if (node is not null)
        {
            var theme = TalentCatalog.FindTheme(node.ThemeId);
            if (string.Equals(lang, LangEn, StringComparison.OrdinalIgnoreCase))
            {
                var badgeEn = theme is not null
                    ? $"{theme.NameEn.ToUpperInvariant()} {node.TierBadgeEn}"
                    : node.TierBadgeEn;
                return (node.NameEn, node.DescEn, badgeEn);
            }

            var badgeZh = theme is not null
                ? $"{theme.NameZh} {node.TierBadgeZh}"
                : node.TierBadgeZh;
            return (node.NameZh, node.DescZh, badgeZh);
        }

        return (def.Name, def.Description, def.ChainBadge);
    }

    private static Font? _bundledUiFont;
    private static Font? _displaySerifFont;

    /// <summary>Gets the bundled bilingual Latin + CJK UI sans font (consistent across Desktop and WebAssembly).</summary>
    public static Font GetUiFont()
    {
        if (_bundledUiFont is not null && GodotObject.IsInstanceValid(_bundledUiFont))
            return _bundledUiFont;

        var cjkFallback = ResourceLoader.Exists("res://Assets/Fonts/UiSansCJK.ttf")
            ? ResourceLoader.Load<FontFile>("res://Assets/Fonts/UiSansCJK.ttf")
            : null;
        var latinSans = ResourceLoader.Exists("res://Assets/Fonts/UiSansLatin.ttf")
            ? ResourceLoader.Load<FontFile>("res://Assets/Fonts/UiSansLatin.ttf")
            : null;

        if (latinSans is not null)
        {
            if (cjkFallback is not null && !ReferenceEquals(cjkFallback, latinSans))
                latinSans.Fallbacks = [cjkFallback];
            _bundledUiFont = latinSans;
            return _bundledUiFont;
        }

        _bundledUiFont = cjkFallback ?? ThemeDB.FallbackFont;
        return _bundledUiFont;
    }

    /// <summary>Gets a Gothic CJK-capable serif display font for ceremonial titles, tarot headers, and scrolls.</summary>
    public static Font GetDisplaySerifFont()
    {
        if (_displaySerifFont is not null && GodotObject.IsInstanceValid(_displaySerifFont))
            return _displaySerifFont;

        var uiFallback = GetUiFont();
        var cjkFallback = ResourceLoader.Exists("res://Assets/Fonts/UiSansCJK.ttf")
            ? ResourceLoader.Load<FontFile>("res://Assets/Fonts/UiSansCJK.ttf")
            : null;
        var serif = ResourceLoader.Exists("res://Assets/Fonts/GothicDisplaySerif.ttf")
            ? ResourceLoader.Load<FontFile>("res://Assets/Fonts/GothicDisplaySerif.ttf")
            : null;
        if (serif is not null)
        {
            var fallbacks = new Godot.Collections.Array<Font>();
            if (cjkFallback is not null && !ReferenceEquals(cjkFallback, serif))
                fallbacks.Add(cjkFallback);
            if (uiFallback is not null && !ReferenceEquals(uiFallback, serif) && !ReferenceEquals(uiFallback, cjkFallback))
                fallbacks.Add(uiFallback);
            if (fallbacks.Count > 0)
                serif.Fallbacks = fallbacks;
            _displaySerifFont = serif;
            return _displaySerifFont;
        }

        _displaySerifFont = uiFallback;
        return _displaySerifFont;
    }

    /// <summary>Creates a Godot <see cref="Theme" /> configured with the bundled bilingual font.</summary>
    public static Theme CreateLocalizedTheme() => new()
    {
        DefaultFont = GetUiFont(),
        DefaultFontSize = 16
    };
}
