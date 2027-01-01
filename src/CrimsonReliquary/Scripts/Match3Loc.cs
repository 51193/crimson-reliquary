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
        ["menu.prop.start"] = ("掀开天鹅绒 · 开启新局", "LIFT SHROUD · NEW RUN"),
        ["menu.prop.resume"] = ("银弩 · 返回当前战局", "RESUME HUNT"),
        ["menu.prop.continue"] = ("猎魔编年史 · 读档", "LOAD CHRONICLE"),
        ["menu.prop.load"] = ("封蜡存档卷轴", "LOAD SAVES"),
        ["menu.prop.asc_silver"] = ("星盘 · 银月 A0", "ORRERY · A0 SILVER"),
        ["menu.prop.asc_blood"] = ("血蚀星盘 · A{0}", "ECLIPSE DIAL · A{0}"),
        ["menu.prop.lang"] = ("羊皮手札 · 中文", "FOLIO · ENGLISH"),
        ["menu.prop.quit"] = ("熄灭烛火", "QUIT"),
        ["menu.scroll.1"] = ("封蜡卷轴 · 壹", "ARCHIVE I"),
        ["menu.scroll.2"] = ("封蜡卷轴 · 贰", "ARCHIVE II"),
        ["menu.scroll.3"] = ("封蜡卷轴 · 叁", "ARCHIVE III"),
        ["menu.scroll.unsealed"] = ("空白卷轴", "Unsealed"),
        ["menu.whisper.idle"] = ("点击书桌上的圣器互动 — 拨动星盘调节 A0–A15 血月蚀度，掀开天鹅绒开启猎魔", "Click any heirloom on the desk — turn the Eclipse Orrery (A0–A15) or lift the shroud to hunt"),
        ["menu.whisper.start"] = ("【开启新局】掀开绣金猩红桌布，在当前血月蚀度下开启猎魔征程", "[NEW RUN] Peel back the gold-embroidered velvet shroud under the current eclipse tier"),
        ["menu.whisper.resume"] = ("【返回战局】拾起银弩箭矢，无缝回到正在进行的猎魔对局", "[RESUME] Take up the silver bolt and seamlessly return to your active run"),
        ["menu.whisper.continue"] = ("【继续上次进度】翻开皮革编年史，读取最近一次自动/手动存档", "[CONTINUE] Open the leather Chronicle Grimoire to resume your most recent save"),
        ["menu.whisper.continue_empty"] = ("【编年史空白】尚无可用存档记录，请先掀开桌布开始新冒险", "[CHRONICLE EMPTY] No saved hunt recorded yet — lift the shroud to start a new run"),
        ["menu.whisper.load"] = ("【封蜡存档卷轴】展开或收起 3 份封蜡存档卷轴（左键读档 · 右键删除）", "[ARCHIVE SCROLLS] Unfurl the 3 wax-sealed save scrolls (Left-Click Load · Right-Click Delete)"),
        ["menu.whisper.asc"] = ("【血蚀 A{0} · {1}】{2}（左键/滚轮 +1 · 右键 -1）", "[A{0} · {1}] {2} (L-Click/Wheel +1 · R-Click -1)"),
        ["menu.codex.btn"] = ("❖ 血契总览 (A{0}/15)", "❖ Blood Codex (A{0}/15)"),
        ["menu.codex.title"] = ("血月蚀度 · 十五重血契典籍", "BLOOD MOON ASCENSION · 15-TIER CODEX"),
        ["menu.codex.sub"] = ("机制逐级叠加 · 蚀度越高血月越赤红，窗外星象与魔物军团随之异变", "All unlocked tiers stack cumulatively · Deeper eclipses crimson the chamber & evolve foes"),
        ["menu.codex.cleared"] = ("✦ 已征服", "✦ CONQUERED"),
        ["menu.codex.active"] = ("◆ 已激活", "◆ ACTIVE"),
        ["menu.codex.selected"] = ("★ 当前选中", "★ SELECTED"),
        ["menu.codex.close"] = ("合上血契典籍", "Close Codex"),
        ["menu.codex.highest"] = ("最高征服记录：A{0}", "Highest Conquered: A{0}"),
        ["menu.codex.none_cleared"] = ("尚未留下征服印记", "No Conquered Seal Yet"),
        ["menu.whisper.lang"] = ("【羽毛笔手札】点击蘸墨切换界面语言（简体中文 ⇄ English）", "[ILLUMINATED FOLIO] Dip the quill to toggle interface language (English ⇄ 简体中文)"),
        ["menu.whisper.quit"] = ("【熄灭烛火】扣上黄铜熄烛器，合上今夜的猎魔书房", "[SNUFF CANDLE] Lower the brass snuffer to extinguish the study candle and exit"),
        ["menu.whisper.scroll_load"] = ("【左键读取】解开「{0}」封蜡立即继续征程（右键点击可销毁该卷轴）", "[LEFT-CLICK LOAD] Break the wax seal on {0} to resume seamlessly (Right-Click to delete)"),
        ["menu.whisper.scroll_empty"] = ("【空白羊皮卷】{0} 尚无封存记录", "[BLANK PARCHMENT] {0} holds no sealed record yet"),
        ["menu.whisper.scrolls_open"] = ("点击展开的封蜡卷轴载入猎魔存档 — 再次点击左侧卷轴匣收起", "Click an unfurled wax-sealed scroll to load a save — click the scroll rack to close"),
        ["hud.ascension"] = ("【血蚀 A{0}】", "[A{0}]"),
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
        ["hud.skills_hint"] = ("❖ 主动圣器槽 · 待海克斯解锁", "❖ Active Relic Slot · Locked"),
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
        ["draft.subtitle"] = ("汲取经验晋升 · 点亮递进天赋链或主题专长", "Level up to advance tiered talent lines or claim theme perks"),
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
        ["shop.pair_hint"] = ("★ 超武配对！", "★ Evolution Pair!"),
        ["shop.sec.weapons"] = ("核心天赋 I", "CORE PAGES I"),
        ["shop.sec.relic"] = ("核心天赋 II", "CORE PAGES II"),
        ["shop.sec.merc"] = ("名牌天赋页", "TALENT PAGES"),
        ["shop.sec.supply"] = ("珍稀与补给", "RARE & SUPPLY"),
        ["shop.kind.weapon"] = ("武器", "WEAPON"),
        ["shop.kind.accessory"] = ("圣物", "RELIC"),
        ["shop.kind.merc"] = ("佣兵", "MERC"),
        ["shop.kind.heal"] = ("补给", "ELIXIR"),
        ["shop.kind.scroll"] = ("卷轴", "SCROLL"),
        ["shop.elixir.name"] = ("圣银修补圣水", "Sanctum Repair Elixir"),
        ["shop.elixir.desc"] = ("恢复圣坛耐久，满血 +1 上限", "Heals Sanctum (+1 Max HP if full)"),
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
        ["build.relics_mercs"] = ("已获取主题专长与本局禁用", "STANDALONE PERKS & BANNED THEMES"),
        ["build.augments"] = ("本局禁用主题（血蜡封印）", "BANNED THEMES THIS RUN"),
        ["build.gem_legend"] = ("点亮低阶天赋解锁高阶，升至满阶自动触发超武进化与全编圣堂佣兵！", "Unlock higher tiers sequentially — reaching Lv.5 auto-evolves Super-Weapons & full Vanguard squad!"),
        ["prep.title"] = ("本局血月主题筹备", "PRE-RUN THEME PREPARATION"),
        ["prep.sub"] = ("本局激活 4 核心 + 3 辅助主题（共 74 个天赋节点），其余 3 个主题已血蜡封印", "4 Core + 3 Support Themes active (74 nodes) · 3 Themes wax-sealed for this run"),
        ["prep.active_core"] = ("激活核心主题 (4/6)", "ACTIVE CORE THEMES (4/6)"),
        ["prep.active_support"] = ("激活辅助主题 (3/4)", "ACTIVE SUPPORT THEMES (3/4)"),
        ["prep.banned"] = ("本局禁用主题 (3 血蜡封印)", "BANNED THIS RUN (3 WAX-SEALED)"),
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
        ["shop.synergy_ready"] = ("★ 可进化超武!", "★ EVOLVES!"),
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
        ("银月守望", "标准 9 关银月巡猎体验，无额外血契惩罚。"),
        ("躁动兽潮", "精英魔物更早且更密集混入波次（魔物基础生命小幅提升）。"),
        ("残损圣坛", "开局圣坛护盾上限由 5 降至 4。"),
        ("蔓延咒锁", "棋盘诅咒锁块上限 +2；自第 2 关起开局预锁 2 格宝石。"),
        ("贪婪黑市", "黑市商品涨价 15%；商店刷新起始费用由 4g 升至 8g。"),
        ("绯红狂潮", "波次间隔缩短、怪群数量 +1、全体魔物移速加快。"),
        ("铁壁霸体", "精英击退抗性提升至 78%，受击退后获得 1.6 秒 -40% 霸体减伤。"),
        ("血月什一税", "无伤通关金币奖励减半；海克斯三选一改为全局共享 1 次免费刷新。"),
        ("双重咒印", "女妖与首领施加的诅咒锁块升级为 2 层封印（首消裂解、次消净化）。"),
        ("血契铸兵", "武器进化门槛提升至 Lv.5（铁匠 Lv.4），但超武对 30% 血以下敌人 +15% 处决伤害。"),
        ("血石侵蚀", "关卡中途降下不可交换的【血石】障碍；邻消或爆破击碎可获 +3g 与 -1.5 秒技能冷却！"),
        ("猩红狂怒", "敌人闯入圣坛内圈 1/3 区域时移速飙升 +45%；首领单次爆发承伤上限收紧。"),
        ("封蜡黑市", "黑市货架每轮随机 1 格被血蜡封印，需额外支付 +4g 启封方可购买。"),
        ("色盾精英", "精英魔物生成时携带 4 色宝石结界护盾；对应颜色宝石/佣兵造成 2.0× 破盾伤害并减速！"),
        ("灾厄大领主", "三章大首领血量跌破 55% 时触发专属二阶段机制（蝠群护卫/双层咒印/血月狂涌）。"),
        ("终末血蚀", "第 9 关击败德古拉后触发【双领主终末试炼】；通关后不再自动免费回血。")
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
    ///     Replaces decorative Unicode symbols unsupported by Godot's built-in
    ///     WebAssembly fallback font with clean ASCII equivalents on Web builds,
    ///     while leaving desktop builds untouched.
    /// </summary>
    public static string FormatForPlatform(string text)
    {
        if (string.IsNullOrEmpty(text) || !OS.HasFeature("web"))
            return text;

        return text
            .Replace("❖ ", string.Empty, StringComparison.Ordinal)
            .Replace("❖", "+", StringComparison.Ordinal)
            .Replace("✦ ", string.Empty, StringComparison.Ordinal)
            .Replace(" ✦", string.Empty, StringComparison.Ordinal)
            .Replace("✦", "*", StringComparison.Ordinal)
            .Replace("◆", "#", StringComparison.Ordinal)
            .Replace("◇", "-", StringComparison.Ordinal)
            .Replace("⚜ ", string.Empty, StringComparison.Ordinal)
            .Replace("⚜", string.Empty, StringComparison.Ordinal)
            .Replace("♪ ", string.Empty, StringComparison.Ordinal)
            .Replace("♪", string.Empty, StringComparison.Ordinal)
            .Replace("✕ ", "X ", StringComparison.Ordinal)
            .Replace("✕", "X", StringComparison.Ordinal)
            .Replace("⚡", string.Empty, StringComparison.Ordinal)
            .Replace("✋", string.Empty, StringComparison.Ordinal)
            .Replace("⏸ ", "|| ", StringComparison.Ordinal)
            .Replace("⏸", "||", StringComparison.Ordinal)
            .Replace("▶ ", "> ", StringComparison.Ordinal)
            .Replace("▶", ">", StringComparison.Ordinal)
            .Replace("◀ ", "< ", StringComparison.Ordinal)
            .Replace("◀", "<", StringComparison.Ordinal)
            .Replace("▴", "^", StringComparison.Ordinal)
            .Replace("▾", "v", StringComparison.Ordinal)
            .Replace("↻ ", string.Empty, StringComparison.Ordinal)
            .Replace("↻", "R", StringComparison.Ordinal)
            .Replace("→", "->", StringComparison.Ordinal)
            .Replace("⇄", "<->", StringComparison.Ordinal)
            .Replace("★", "*", StringComparison.Ordinal)
            .Replace("■", "*", StringComparison.Ordinal)
            .Replace("●", "*", StringComparison.Ordinal)
            .Replace("⬢", "*", StringComparison.Ordinal)
            .Replace("▲", "*", StringComparison.Ordinal)
            .Replace("─", "-", StringComparison.Ordinal)
            .Replace("：", ": ", StringComparison.Ordinal)
            .Replace("、", ", ", StringComparison.Ordinal);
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
                var badgeEn = theme is not null ? $"{theme.NameEn.ToUpperInvariant()} · {node.TierBadgeEn}" : node.TierBadgeEn;
                return (node.NameEn, node.DescEn, badgeEn);
            }

            var badgeZh = theme is not null ? $"{theme.NameZh} · {node.TierBadgeZh}" : node.TierBadgeZh;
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
