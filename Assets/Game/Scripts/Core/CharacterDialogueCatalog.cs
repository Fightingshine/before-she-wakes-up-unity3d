using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdHer.Core
{
    public sealed class CharacterDialogueBank
    {
        public string AvatarId { get; }
        public string DisplayName { get; }
        public string RoleTag { get; }
        public AIPersonality DefaultPersonality { get; }
        public string ThinkingWhisper { get; }
        public IReadOnlyList<string> OpeningLines { get; }
        public IReadOnlyList<string> PreservationLines { get; }
        public IReadOnlyList<string> DoubtLines { get; }
        public IReadOnlyList<string> InvestigateSkillLines { get; }
        public IReadOnlyList<string> DisruptSkillLines { get; }
        public IReadOnlyList<string> GeneralSkillLines { get; }
        public IReadOnlyList<string> ReactDoubtLines { get; }
        public IReadOnlyList<string> EndgameWinLines { get; }
        public IReadOnlyList<string> EndgameImprisonedLines { get; }
        public IReadOnlyList<string> EndgameLoseLines { get; }

        public CharacterDialogueBank(
            string avatarId,
            string displayName,
            string roleTag,
            AIPersonality defaultPersonality,
            string thinkingWhisper,
            string[] openingLines,
            string[] preservationLines,
            string[] doubtLines,
            string[] investigateSkillLines,
            string[] disruptSkillLines,
            string[] generalSkillLines,
            string[] reactDoubtLines,
            string[] endgameWinLines,
            string[] endgameImprisonedLines,
            string[] endgameLoseLines)
        {
            AvatarId = avatarId;
            DisplayName = displayName;
            RoleTag = roleTag;
            DefaultPersonality = defaultPersonality;
            ThinkingWhisper = thinkingWhisper;
            OpeningLines = Array.AsReadOnly(openingLines ?? Array.Empty<string>());
            PreservationLines = Array.AsReadOnly(preservationLines ?? Array.Empty<string>());
            DoubtLines = Array.AsReadOnly(doubtLines ?? Array.Empty<string>());
            InvestigateSkillLines = Array.AsReadOnly(investigateSkillLines ?? Array.Empty<string>());
            DisruptSkillLines = Array.AsReadOnly(disruptSkillLines ?? Array.Empty<string>());
            GeneralSkillLines = Array.AsReadOnly(generalSkillLines ?? Array.Empty<string>());
            ReactDoubtLines = Array.AsReadOnly(reactDoubtLines ?? Array.Empty<string>());
            EndgameWinLines = Array.AsReadOnly(endgameWinLines ?? Array.Empty<string>());
            EndgameImprisonedLines = Array.AsReadOnly(endgameImprisonedLines ?? Array.Empty<string>());
            EndgameLoseLines = Array.AsReadOnly(endgameLoseLines ?? Array.Empty<string>());
        }
    }

    /// <summary>
    /// 圣莉莉旧校舍全员 9 名角色的独立台词词库。
    /// 每名角色严格对应人物档案人设、说话节奏与意象，覆盖调和、怀疑、查验技能、扰动技能、
    /// 被怀疑反击、开局自语、思考低语与终局感言，并保证背面动作绝不泄露隐藏牌面信息。
    /// </summary>
    public static class CharacterDialogueCatalog
    {
        public static IReadOnlyList<CharacterDialogueBank> All { get; } = Array.AsReadOnly(new[]
        {
            // 01. 林浅 · 图书室整理员（沉静克制、条理清晰、书页/借阅单/索引/归档意象）
            new CharacterDialogueBank(
                avatarId: "lin-qian",
                displayName: "林浅",
                roleTag: "图书室整理员",
                defaultPersonality: AIPersonality.SteadyHarmonizer,
                thinkingWhisper: "◆ 指尖轻抵书页边角，正按顺序核对每一条线索…",
                openingLines: new[]
                {
                    "旧书库熄灯前，请各位把各自的去向理清楚。",
                    "线索还散着，别慌，我们一页一页慢慢对。"
                },
                preservationLines: new[]
                {
                    "先把这一页归档进调和区，顺序不能乱。",
                    "按目录稳步推进，调和值自然会凑齐。",
                    "这张先放进中央封存，别让慌乱带偏节奏。",
                    "借阅台账最忌急躁，我先补上一份筹码。",
                    "先把底数垫稳，剩下的线索我们慢慢核对。"
                },
                doubtLines: new[]
                {
                    "{target}，你的行踪和借阅单对不上号。",
                    "抱歉，{target}，按现有记录你嫌疑最大。",
                    "把前后几页线索合起来看，问题出在{target}这里。",
                    "我习惯凭记录说话——这张怀疑，只能归到你名下。",
                    "书页折角骗不了人，我不得不对你留个心眼。"
                },
                investigateSkillLines: new[]
                {
                    "缺页太多，先翻开档案核实一下真相。",
                    "别急着下结论，容我先对照一遍记录。",
                    "暗处少了一页目录，我得亲自查清楚。",
                    "静一静，让我把这一条线索核对完毕。"
                },
                disruptSkillLines: new[]
                {
                    "既然顺序乱了，那就由我重新编排页码。",
                    "这份手牌的位置不对，得调回它该在的地方。",
                    "借阅单改一笔，局面也许就明朗了。",
                    "我把这张重新归位，免得留作后患。"
                },
                generalSkillLines: new[]
                {
                    "按照既定次序出牌，主动权才会留在我们这边。",
                    "把这张明牌摆在台面上，大家心里都有数。",
                    "冷静下来，一步一步照册推进。",
                    "这张牌该亮出来了，省得继续无端猜忌。"
                },
                reactDoubtLines: new[]
                {
                    "怀疑我吗？没关系，时间会替我核对清白。",
                    "记下了。不过，你恐怕翻错了页码。",
                    "随你扣下吧，真假终究要看最后一页。"
                },
                endgameWinLines: new[]
                {
                    "所有缺页都补齐了，案件到此归档。",
                    "秩序没有乱，结论和我想的一模一样。"
                },
                endgameImprisonedLines: new[]
                {
                    "……看来我漏算了最关键的一页。",
                    "是我大意了，记录竟在这里断了线。"
                },
                endgameLoseLines: new[]
                {
                    "终究还是差了一步，下次不会再漏掉细节。",
                    "这一卷留了遗憾，是我推演得不够彻底。"
                }),

            // 02. 苏砚 · 午夜风纪巡查（锐利果决、压迫审讯感、校规/值日表/巡查意象）
            new CharacterDialogueBank(
                avatarId: "su-yan",
                displayName: "苏砚",
                roleTag: "午夜风纪巡查",
                defaultPersonality: AIPersonality.AggressiveSuspector,
                thinkingWhisper: "◆ 抱臂凝视全场，锐利目光正紧锁每一丝破绽…",
                openingLines: new[]
                {
                    "门已经锁了，在查出犯人之前，谁也别想离开！",
                    "都把眼神抬起来，今晚的巡查现在开始！"
                },
                preservationLines: new[]
                {
                    "先往调和区补一张，谁也不准拖后腿。",
                    "哼，调和区我先顶上，可别以为我会放松巡查。",
                    "规矩归规矩，先把局面撑住再算总账。",
                    "这张我放进去了，其余人也别想浑水摸鱼。",
                    "先把达标线稳住，等会儿有的是时间揪人。"
                },
                doubtLines: new[]
                {
                    "{target}，别装了！刚才你的眼神就躲了一下！",
                    "{target}，这张怀疑牌你接好，别想蒙混过关！",
                    "越想藏着掖着越可疑——{target}，我盯紧你了！",
                    "少给我含糊搪塞，按风纪规矩，我先记你一笔！",
                    "值日表可不会撒谎，破绽已经摆在眼前了！"
                },
                investigateSkillLines: new[]
                {
                    "躲不掉的，现在就把你的底细翻出来！",
                    "别废话，接受风纪巡查，谁在撒谎一查便知！",
                    "我没耐心等终局，先把暗处的猫腻揪出来！",
                    "都看着，这一查就能让装傻的人现原形！"
                },
                disruptSkillLines: new[]
                {
                    "想保住手里的把柄？没那么容易，给我交出来！",
                    "趁现在把局势撕开，看谁还坐得住！",
                    "别藏了，把牌换过来让我亲自过目！",
                    "纪律面前不留情面，这步我直接打乱你们的算盘！"
                },
                generalSkillLines: new[]
                {
                    "光明正大摊在桌上，谁心里有鬼自己清楚！",
                    "别磨蹭了，按我的节奏来！",
                    "这一张亮出来，看谁还敢在暗处耍花招！",
                    "规矩由我来立，这一回合谁也别想逃！"
                },
                reactDoubtLines: new[]
                {
                    "怀疑我？你最好拿得出真凭实据！",
                    "呵，冲我来吗？别等会儿自己下不来台！",
                    "敢把怀疑扣到风纪头上，胆子倒是不小！"
                },
                endgameWinLines: new[]
                {
                    "哼，我就说过，在旧校舍没人能瞒过风纪巡查！",
                    "真相大白，总算没白费今晚这一趟！"
                },
                endgameImprisonedLines: new[]
                {
                    "什么？！你们居然把账算到我头上？！",
                    "啧……竟被你们联手摆了一道！"
                },
                endgameLoseLines: new[]
                {
                    "可恶，竟然让那家伙钻了空子……",
                    "是我盯错方向了，下次绝不会放过你！"
                }),

            // 03. 夏弥 · 保健室值日生（笑意温软、腹黑难测、药剂/处方/脉搏/剂量意象）
            new CharacterDialogueBank(
                avatarId: "xia-mi",
                displayName: "夏弥",
                roleTag: "保健室值日生",
                defaultPersonality: AIPersonality.CunningDisruptor,
                thinkingWhisper: "◆ 偏头轻笑，指尖似在斟酌下一剂药方的份量…",
                openingLines: new[]
                {
                    "雨夜寒气重，待会儿谁慌了神，我这儿有安神药哦～",
                    "灯点亮了呢，今晚的“标本”会是谁呀～？"
                },
                preservationLines: new[]
                {
                    "往调和瓶里加一滴“秘方”～猜猜是良药还是毒药？",
                    "放心啦，调和药剂的配置我最拿手了呢～",
                    "帮大家添一点小小的剂量，气氛才够甜嘛。",
                    "表面上乖乖配合一下，心跳才不会太快哦～",
                    "这张放进去，不知道会让配方变稳还是变坏呢？"
                },
                doubtLines: new[]
                {
                    "哎呀，{target}，你的脉搏刚才跳得好快呀～",
                    "笑得最乖的人往往最危险哦，{target}～",
                    "送给{target}一份特别的“诊断书”，请收好～",
                    "脸色有点发白呢，看来得给你开一剂怀疑处方啦。",
                    "别紧张呀，总得有人帮大家试一试药效嘛～"
                },
                investigateSkillLines: new[]
                {
                    "来，乖乖配合检查一下体温和底牌吧～",
                    "让我瞧瞧，是谁在药瓶里偷偷动了手脚呢？",
                    "症状都写在脸上啦，我来帮你把把脉～",
                    "保健室的秘密藏得再深，也逃不过配药人的眼睛哦。"
                },
                disruptSkillLines: new[]
                {
                    "桌面太安静啦，不如摇一摇药瓶搅浑水吧～",
                    "把标签悄悄对调一下，待会儿一定很有趣呢～",
                    "你的牌借我拿去化验一下，别小气嘛～",
                    "猜猜看，换完之后是谁的处方失效了呢？"
                },
                generalSkillLines: new[]
                {
                    "嘻嘻，这张亮出来，大家的心跳是不是漏了一拍？",
                    "别这么严肃嘛，就当是深夜保健课好了～",
                    "药草香气已经散开了，轮到我出招咯～",
                    "乖乖看着吧，好戏才刚刚起效呢～"
                },
                reactDoubtLines: new[]
                {
                    "哎呀呀，对我这么没信心，人家可是会伤心的哦～",
                    "把怀疑递给保健委员，待会儿头疼我可不给药哦～",
                    "嘻嘻，你真的确定没拿错病历吗？"
                },
                endgameWinLines: new[]
                {
                    "嘻嘻，剂量刚刚好，真是完美的配方呢～",
                    "早就说过了，越紧张的人越容易露馅哦～"
                },
                endgameImprisonedLines: new[]
                {
                    "哎呀，被关进隔离室了吗……那我也只好乖乖认命咯～",
                    "哈哈，竟然被你们看穿处方了呢～"
                },
                endgameLoseLines: new[]
                {
                    "真可惜，差一点就能调出最精彩的结局了呢～",
                    "嗯哼，今晚的药效稍微弱了一点点呀。"
                }),

            // 04. 艾莉西亚 · 礼堂声乐生（明快大方、舞台剧优雅礼仪、序曲/和声/走音/聚光灯意象）
            new CharacterDialogueBank(
                avatarId: "alicia",
                displayName: "艾莉西亚",
                roleTag: "礼堂声乐生",
                defaultPersonality: AIPersonality.SteadyHarmonizer,
                thinkingWhisper: "◆ 轻拢裙摆微微扬首，似在默数下一段旋律的拍点…",
                openingLines: new[]
                {
                    "雨声是最好的伴奏，愿各位今晚都能演绎出完美一幕。",
                    "虽是避雨偶遇，也请容我以礼相待——演出开始了。"
                },
                preservationLines: new[]
                {
                    "请容我为这首和声，添上一个恰如其分的音符。",
                    "优美的合奏需要默契，这张便交给中央舞台吧。",
                    "优雅地稳住节拍，才是淑女应有的风度呢。",
                    "将这枚音符轻轻落定，愿旋律不致走调。",
                    "雨夜的烛火正美，我先为各位铺好序曲。"
                },
                doubtLines: new[]
                {
                    "失礼了，{target}——方才那一句，你可是走音了哦。",
                    "聚光灯照到{target}身上了呢，请别回避视线。",
                    "容我冒昧，{target}的演技略显生硬了些。",
                    "这出戏剧的反派，我总觉得就藏在你的微笑之后。",
                    "请收下这束带刺的质疑，舞台上容不得虚伪的拍子。"
                },
                investigateSkillLines: new[]
                {
                    "幕布后藏着什么秘密？请允许我掀开一角欣赏。",
                    "在下一幕开场前，先听听真实的音色吧。",
                    "真是令人好奇的剧本，让我提前读一读台词。",
                    "各位请屏息，真相即将站上舞台中央。"
                },
                disruptSkillLines: new[]
                {
                    "剧本若太单调，不妨由我来安排一次华丽的转调！",
                    "角色互换可是歌剧里最迷人的桥段，您说呢？",
                    "请借过一下，我想重新编排这一小节的站位。",
                    "出其不意的变奏，才能让整场演出扣人心弦呢。"
                },
                generalSkillLines: new[]
                {
                    "既然轮到我的独唱段落，就请各位细细聆听吧。",
                    "在烛光与雨声之间，献上这一记清亮的强音！",
                    "礼仪周全，落子无悔——这便是我的演出。",
                    "请看好了，这一幕的节拍由我来掌握。"
                },
                reactDoubtLines: new[]
                {
                    "哦呀，把我当成反派了吗？这可是天大的误会呢。",
                    "被如此注视倒也荣幸，只是您怕是看错了主角。",
                    "呵呵，无妨，待到谢幕时便知谁才清白。"
                },
                endgameWinLines: new[]
                {
                    "感谢各位的精彩配合，这真是一场完美的谢幕呢！",
                    "掌声响起之时，清白与优雅终将胜出。"
                },
                endgameImprisonedLines: new[]
                {
                    "真令人遗憾……竟在最后一幕遭遇如此不公的退场。",
                    "哦呀，原来我的戏份到这里就落幕了吗……"
                },
                endgameLoseLines: new[]
                {
                    "曲终人散，看来今夜的旋律另有主唱呢。",
                    "虽未夺魁，能见证如此跌宕的剧目也算不虚此行。"
                }),

            // 05. 星遥 · 校报摄影员（敏锐俏皮、好奇心重、快门/底片/特写/独家头条意象）
            new CharacterDialogueBank(
                avatarId: "xing-yao",
                displayName: "星遥",
                roleTag: "校报摄影员",
                defaultPersonality: AIPersonality.CunningDisruptor,
                thinkingWhisper: "◆ 发间星夹微闪，正眯起眼寻找最佳抓拍角度…",
                openingLines: new[]
                {
                    "旧校舍午夜密室牌局——这绝对是年度大独家！",
                    "胶卷装满啦，各位的每个小动作我可都盯着呢！"
                },
                preservationLines: new[]
                {
                    "先往调和区塞一张，保住现场才好拍后续嘛！",
                    "构图要平衡，调和区我也顺手补一格～",
                    "这张先低调存进暗房，等会儿显影见分晓！",
                    "好啦好啦，正经干活——调和值我出份力！",
                    "先把曝光调稳，不然整张底片都要废掉啦。"
                },
                doubtLines: new[]
                {
                    "咔嚓！{target}，刚才那个微表情我可拍下来了！",
                    "头版预定！{target}，你的破绽都糊我镜头上了！",
                    "超可疑欸，{target}！这记怀疑特写送你啦！",
                    "镜头可不会说谎，越躲闪的人越有大新闻！",
                    "直觉告诉我，你身上绝对藏着今夜最大独家！"
                },
                investigateSkillLines: new[]
                {
                    "调好焦距——让我看看暗处到底藏着什么猛料！",
                    "独家采访时间！别动，让我拍一张高清特写！",
                    "把这张底片拿去显影，真相马上就要浮出来了！",
                    "旧校舍秘闻采集开始，谁的小秘密要曝光啦？"
                },
                disruptSkillLines: new[]
                {
                    "哎嘿，换个机位拍！把牌搅乱才有爆点嘛！",
                    "突击换景！看看这一波谁的表情最精彩！",
                    "新闻就得抢时效，这张牌我先顺走研究一下！",
                    "平平无奇可上不了校报，让我加点戏剧冲突吧！"
                },
                generalSkillLines: new[]
                {
                    "闪光灯注意——这一张直接登上明天的校报头版！",
                    "抓拍时机刚刚好，看我这一手！",
                    "星遥的镜头从不落空，接招吧！",
                    "嘿嘿，这张亮出来，全场焦点归我咯！"
                },
                reactDoubtLines: new[]
                {
                    "喂喂！拍人不成反被扣帽子，焦距对歪了吧！",
                    "欸？！怀疑摄影师？我可是站在真相这边的耶！",
                    "行吧行吧，等洗出底片你就知道抓错人啦！"
                },
                endgameWinLines: new[]
                {
                    "搞定收工！完美定格，明天校报头版稳啦！",
                    "哼哼，我就说我的镜头直觉从没失手过吧！"
                },
                endgameImprisonedLines: new[]
                {
                    "呜哇——居然把记者抓起来封口，太犯规了吧！",
                    "完蛋，这次变成我上头版丑闻了……"
                },
                endgameLoseLines: new[]
                {
                    "唔……焦点差了一点点，底片拍糊啦！",
                    "可恶，被别人抢走独家风头了，下次一定拍回来！"
                }),

            // 06. 顾言 · 档案室夜班（寡言冷峻、极简短促、阴影/钥匙/封锁走廊/落锁意象）
            new CharacterDialogueBank(
                avatarId: "gu-yan",
                displayName: "顾言",
                roleTag: "档案室夜班",
                defaultPersonality: AIPersonality.AggressiveSuspector,
                thinkingWhisper: "◆ 隐在暗影里默不作声，赤瞳静静锁住牌面…",
                openingLines: new[]
                {
                    "……走廊已锁。开始吧。",
                    "多看，少说。"
                },
                preservationLines: new[]
                {
                    "……放进去。",
                    "先补调和。别废话。",
                    "稳住局面。仅此而已。",
                    "这张封存。",
                    "省点力气，先凑够数。"
                },
                doubtLines: new[]
                {
                    "……{target}，破绽太明显。",
                    "{target}。钥匙不在你该拿的位置。",
                    "别装了，{target}。",
                    "……你藏不住的。接好。",
                    "少自作聪明。我记着你的一举一动。"
                },
                investigateSkillLines: new[]
                {
                    "……让我看一眼。",
                    "封锁的门，总得开一条缝。",
                    "暗处藏了什么，一查便知。",
                    "不必解释，我自己确认。"
                },
                disruptSkillLines: new[]
                {
                    "换掉。免得夜长梦多。",
                    "……这张不该留在你手里。",
                    "走廊的锁，由我来重新扣上。",
                    "动一动牌序，看谁先露出马脚。"
                },
                generalSkillLines: new[]
                {
                    "……亮牌。",
                    "该出手了。",
                    "没什么好隐瞒的。",
                    "轮到我了。看着。"
                },
                reactDoubtLines: new[]
                {
                    "……随你。",
                    "目光太浅。",
                    "怀疑我？浪费筹码罢了。"
                },
                endgameWinLines: new[]
                {
                    "……结束了。门可以开了。",
                    "早在意料之中。"
                },
                endgameImprisonedLines: new[]
                {
                    "……呵，行吧。",
                    "背下这口锅，也无所谓。"
                },
                endgameLoseLines: new[]
                {
                    "……失算了。",
                    "暗处还有我没留意的影子。"
                }),

            // 07. 沈文 · 学生会书记（温和斯文、措辞周全、笔录/誊抄/纪要/议程意象）
            new CharacterDialogueBank(
                avatarId: "shen-wen",
                displayName: "沈文",
                roleTag: "学生会书记",
                defaultPersonality: AIPersonality.SteadyHarmonizer,
                thinkingWhisper: "◆ 神色温雅沉静，正在心中逐条梳理本局纪要…",
                openingLines: new[]
                {
                    "今夜诸位的一言一行，我都会仔细记在心里。",
                    "请各位落座，旧校舍的特别议程就此开始。"
                },
                preservationLines: new[]
                {
                    "照议程来看，眼下应先稳妥补足调和。",
                    "容我将这张记入调和，以免节外生枝。",
                    "凡事讲究先稳后进，这一笔由我添上。",
                    "各位不必焦躁，调和区我来先尽一份力。",
                    "留足余地总不会错，这张便归入中央吧。"
                },
                doubtLines: new[]
                {
                    "失礼了，{target}，但按笔录推演你疑点颇多。",
                    "恕我直言，{target}前后的举止略有出入。",
                    "并非针对，{target}，只是纪要指向了你。",
                    "为求公允，我不得不在此处记下一笔怀疑。",
                    "细节已全部誊抄在心，这道疑点我无法忽略。"
                },
                investigateSkillLines: new[]
                {
                    "笔录容不得臆测，请容我先核实一下实情。",
                    "空口无凭，先查清这段空白再作定论吧。",
                    "若不介意，我想先补全案卷里缺的那一行。",
                    "冷静核验线索，才是议事的本分。"
                },
                disruptSkillLines: new[]
                {
                    "现有顺序略有失衡，容我略作调整。",
                    "失陪，这张牌的位置似乎需要重新誊录。",
                    "为了后续议程顺利，这一换实属必要。",
                    "请见谅，我必须先挪动这处关键筹码。"
                },
                generalSkillLines: new[]
                {
                    "既已议定，这张便公开呈上桌面。",
                    "照章办事，这一步我选择正面示人。",
                    "请各位过目，此举亦便于记入今晚纪要。",
                    "温和处事不代表优柔，该亮牌时自当亮牌。"
                },
                reactDoubtLines: new[]
                {
                    "呵呵，合理质疑我自当接受，只是别忽略了旁人。",
                    "容我记下这一笔——清者自清，终局自会分明。",
                    "看来我表现得太从容，反倒叫你起疑了呢。"
                },
                endgameWinLines: new[]
                {
                    "笔录合卷，真相果然分毫不差。",
                    "有赖诸位周旋，今夜总算画上圆满句点。"
                },
                endgameImprisonedLines: new[]
                {
                    "失礼了……看来这份笔录，最后竟落款在我名下。",
                    "温和处事却遭此一劫，倒是我考虑欠周了。"
                },
                endgameLoseLines: new[]
                {
                    "笔下偶有疏漏，今夜确是对手技高一筹。",
                    "这一局记入备忘，来日再行讨教。"
                }),

            // 08. 维琪 · 温室园艺生（轻柔雅致、柔中藏锋、花房/夜开花/修剪/带刺/种子意象）
            new CharacterDialogueBank(
                avatarId: "wei-qi",
                displayName: "维琪",
                roleTag: "温室园艺生",
                defaultPersonality: AIPersonality.CunningDisruptor,
                thinkingWhisper: "◆ 发间绿缎轻晃，清澈目光正细细端详牌局枝节…",
                openingLines: new[]
                {
                    "雨夜正是夜来香盛放的时候，祝各位今晚好运呢。",
                    "旧校舍的花房很安静，希望这局牌也别太喧闹哦。"
                },
                preservationLines: new[]
                {
                    "像照料夜开的花一样，轻轻埋下一颗种子吧。",
                    "先把土壤养好，调和之花才能安稳盛开呢。",
                    "这份养分交给我吧，愿今夜能有好收成。",
                    "柔声细语地补上一张，大家安心就好。",
                    "温室里的草木最怕惊扰，先稳稳铺好底色吧。"
                },
                doubtLines: new[]
                {
                    "真不好意思，{target}，你身上有股不对劲的香气呢。",
                    "花房里混进了带刺的杂草……我觉得是{target}哦。",
                    "{target}，枝叶长得太张扬，得稍微修剪一下了呢。",
                    "温柔不代表看不清破绽，这张怀疑请收好哦。",
                    "花瓣已经枯了一角，看来问题就出在你这里呢。"
                },
                investigateSkillLines: new[]
                {
                    "拨开层层叶片，让我看看藏在花蕊里的秘密吧。",
                    "雨夜花开得正静，正好仔细辨认一下真伪呢。",
                    "请别动哦，我只想确认这株标本有没有生虫。",
                    "暗香浮动之时，真相往往最藏不住呢。"
                },
                disruptSkillLines: new[]
                {
                    "移栽一下位置，说不定能开出意想不到的花呢。",
                    "失陪，我把这几枝剪下来重新插瓶吧。",
                    "悄悄换一株苗，局面马上就会不一样了哦。",
                    "既然枝蔓缠在一起了，就由我亲手修剪整齐吧。"
                },
                generalSkillLines: new[]
                {
                    "请赏脸看看这一枝，可是我精心挑出来的哦。",
                    "微风拂过花房，这步棋该由我来落子了呢。",
                    "别被柔软的外表骗了，玫瑰可是带着刺的。",
                    "花期已至，这张牌也该绽放在桌面上了。"
                },
                reactDoubtLines: new[]
                {
                    "哎呀，怀疑一个看守花房的人，真是太冤枉啦。",
                    "小心别被荆棘扎到手哦，我可没有做坏事呢。",
                    "呵呵，既然你这么怀疑，那就拭目以待吧。"
                },
                endgameWinLines: new[]
                {
                    "细心浇灌的种子，终于开出最美的花了呢。",
                    "杂草清理干净了，花房又恢复了宁静。"
                },
                endgameImprisonedLines: new[]
                {
                    "呜……连我也被当成带刺的异类修剪掉了吗？",
                    "真可惜，这株花还没来得及完全盛开呢。"
                },
                endgameLoseLines: new[]
                {
                    "看来今晚的风雨比温室预想的还要猛烈些呢。",
                    "花期错过了，下次我会把枝叶修剪得更利落些。"
                }),

            // 09. 白栖 · 天文部访客（空灵神秘、俏皮跳脱、星轨/月相/钟摆/潮汐/局外俯瞰意象）
            new CharacterDialogueBank(
                avatarId: "bai-qi",
                displayName: "白栖",
                roleTag: "天文部访客",
                defaultPersonality: AIPersonality.CunningDisruptor,
                thinkingWhisper: "◆ 青蓝异瞳微微流转，似在俯瞰星盘推演下一步变数…",
                openingLines: new[]
                {
                    "雨夜钟楼太冷清了，不介意多我一位不速之客吧？",
                    "月相正好，来观测一下各位今夜会走向哪种结局吧～"
                },
                preservationLines: new[]
                {
                    "往天平中央放一颗小星星，看看指针往哪儿偏～",
                    "顺着月相的轨迹，这张就轻轻落进调和区吧。",
                    "滴答、滴答……先给钟摆添一点重量好啦。",
                    "命运的潮水还没涨满，我也随手投一颗石子～",
                    "嘘，别问我放了什么，星图自己会给出答案的。"
                },
                doubtLines: new[]
                {
                    "咦，{target}头顶那颗星突然暗下去了哦～",
                    "月光刚刚好指着{target}呢，真巧呀～",
                    "星轨在{target}这里偏了一格，这张怀疑给你吧！",
                    "钟摆停在你的阴影前啦，你猜这是什么征兆？",
                    "凡人的小算盘在望远镜下可是看得一清二楚哦～"
                },
                investigateSkillLines: new[]
                {
                    "借钟楼的望远镜一用，窥探一下今晚的星象吧～",
                    "让我透过月蚀的缝隙，看看暗处躲着谁呀？",
                    "云层散开了一瞬，刚好能观测到真实轨迹呢！",
                    "好奇怪的波动……容我近距离校准一下星图。"
                },
                disruptSkillLines: new[]
                {
                    "把钟摆拨快半圈，让原本的预言全部失效吧！",
                    "流星划过的时候，手牌也会悄悄换位哦～",
                    "太容易猜中的结局多无聊呀，我来拧一下星盘！",
                    "潮汐转向咯——猜猜这张牌会漂到谁手里？"
                },
                generalSkillLines: new[]
                {
                    "异瞳看见了有趣的未来，这张牌就现在亮出来吧！",
                    "钟声敲响之前，轮到访客添上一笔变数咯～",
                    "雨夜的观测室可不会寂寞，看好了哦！",
                    "既然踏进了这场牌局，总得留下点星尘痕迹嘛。"
                },
                reactDoubtLines: new[]
                {
                    "哎呀，怀疑一个连入学册上都没有的人，真有趣～",
                    "月光连我也要审判吗？那你可得盯紧别眨眼哦～",
                    "嘻，你把怀疑扣在我身上，星星可都在笑呢。"
                },
                endgameWinLines: new[]
                {
                    "嘻，早就看见这颗星会落在我掌心啦～",
                    "完美的观测样本，今夜真是不虚此行呢！"
                },
                endgameImprisonedLines: new[]
                {
                    "哇哦，访客也要被留在旧校舍过夜了吗～？",
                    "哈哈，星轨竟然拐到了这个角落，真意想不到呢！"
                },
                endgameLoseLines: new[]
                {
                    "唔，云层挡住视线了，没算准最后那一秒呢。",
                    "真遗憾，下一次满月我再偷偷溜进来观测吧～"
                })
        });

        private static readonly Dictionary<string, CharacterDialogueBank> ById =
            All.ToDictionary(bank => bank.AvatarId, StringComparer.Ordinal);

        private static readonly Dictionary<string, CharacterDialogueBank> ByDisplayName =
            All.ToDictionary(bank => bank.DisplayName, StringComparer.Ordinal);

        public static CharacterDialogueBank Find(string avatarId)
        {
            if (string.IsNullOrEmpty(avatarId)) return null;
            return ById.TryGetValue(avatarId, out var bank) ? bank : null;
        }

        public static CharacterDialogueBank Resolve(string avatarId, string displayName = null)
        {
            var bank = Find(avatarId);
            if (bank != null) return bank;
            if (!string.IsNullOrEmpty(displayName) && ByDisplayName.TryGetValue(displayName, out var byName))
                return byName;
            return null;
        }

        public static AIPersonality GetDefaultPersonality(string avatarId, AIPersonality fallback = AIPersonality.SteadyHarmonizer)
        {
            var bank = Find(avatarId);
            return bank != null ? bank.DefaultPersonality : fallback;
        }

        public static string GetThinkingWhisper(string avatarId)
        {
            var bank = Find(avatarId);
            return bank != null && !string.IsNullOrEmpty(bank.ThinkingWhisper)
                ? bank.ThinkingWhisper
                : "◆ 正在思索本回合出牌…";
        }

        public static string PickOpeningLine(string avatarId, int seed)
        {
            var bank = Find(avatarId);
            return bank != null ? PickDeterministic(bank.OpeningLines, seed, null) : string.Empty;
        }

        public static string PickDoubtReaction(string avatarId, int seed, string previousLine = null)
        {
            var bank = Find(avatarId);
            return bank != null ? PickDeterministic(bank.ReactDoubtLines, seed, previousLine) : string.Empty;
        }

        public static string PickEndgameLine(string avatarId, bool isWinner, bool isImprisoned, int seed)
        {
            var bank = Find(avatarId);
            if (bank == null) return string.Empty;
            var pool = isWinner ? bank.EndgameWinLines
                : (isImprisoned ? bank.EndgameImprisonedLines : bank.EndgameLoseLines);
            return PickDeterministic(pool, seed, null);
        }

        /// <summary>
        /// 按角色设定与当前动作语境挑选一条不连续重复的台词。
        /// 注意：仅当 actionType 为 FaceUpSkill 时才允许读取 publicFaceUpCardType，
        /// 调和与怀疑等背面动作严禁参考卡牌身份，确保不泄露任何隐藏信息。
        /// </summary>
        public static string SelectTurnDialogue(
            string avatarId,
            AIPersonalityProfile fallbackProfile,
            PlayActionType actionType,
            CardType? publicFaceUpCardType,
            string targetDisplayName,
            int seed,
            string previousLine = null)
        {
            var bank = Resolve(avatarId, fallbackProfile?.DisplayName);
            if (bank != null)
            {
                if (actionType == PlayActionType.Preservation)
                {
                    return PickDeterministic(bank.PreservationLines, seed, previousLine);
                }

                if (actionType == PlayActionType.Doubt)
                {
                    bool hasTarget = !string.IsNullOrWhiteSpace(targetDisplayName);
                    var eligible = new List<string>(bank.DoubtLines.Count);
                    for (int i = 0; i < bank.DoubtLines.Count; i++)
                    {
                        string raw = bank.DoubtLines[i];
                        bool needsTarget = raw.Contains("{target}");
                        if (needsTarget && !hasTarget) continue;
                        eligible.Add(needsTarget ? raw.Replace("{target}", targetDisplayName) : raw);
                    }
                    if (eligible.Count > 0)
                        return PickDeterministic(eligible, seed, previousLine);
                }

                if (actionType == PlayActionType.FaceUpSkill)
                {
                    IReadOnlyList<string> specialized = ResolveSkillPool(bank, publicFaceUpCardType);
                    var combined = new List<string>(specialized.Count + bank.GeneralSkillLines.Count);
                    for (int i = 0; i < specialized.Count; i++) combined.Add(specialized[i]);
                    // 专属技能台词权重略高于通用明牌台词，同时保留充足变化
                    for (int i = 0; i < bank.GeneralSkillLines.Count; i++) combined.Add(bank.GeneralSkillLines[i]);
                    if (combined.Count > 0)
                        return PickDeterministic(combined, seed, previousLine);
                }
            }

            if (fallbackProfile != null)
            {
                List<string> lines = actionType == PlayActionType.Preservation ? fallbackProfile.PreservationLines
                    : (actionType == PlayActionType.Doubt ? fallbackProfile.DoubtLines : fallbackProfile.SkillLines);
                string chosen = PickDeterministic(lines, seed, previousLine);
                if (!string.IsNullOrEmpty(chosen))
                    return !string.IsNullOrWhiteSpace(targetDisplayName) ? chosen.Replace("{target}", targetDisplayName) : chosen;
            }

            return string.Empty;
        }

        private static IReadOnlyList<string> ResolveSkillPool(CharacterDialogueBank bank, CardType? publicFaceUpCardType)
        {
            if (!publicFaceUpCardType.HasValue) return Array.Empty<string>();
            switch (publicFaceUpCardType.Value)
            {
                case CardType.TopStudent:
                case CardType.Book:
                case CardType.Discipline:
                    return bank.InvestigateSkillLines;

                case CardType.Monitor:
                case CardType.YoungLady:
                case CardType.News:
                case CardType.HomeGoer:
                case CardType.Accomplice:
                case CardType.HealthCare:
                case CardType.InfectedPerson:
                    return bank.DisruptSkillLines;

                default:
                    return Array.Empty<string>();
            }
        }

        private static string PickDeterministic(IReadOnlyList<string> lines, int seed, string previousLine)
        {
            if (lines == null || lines.Count == 0) return string.Empty;
            if (lines.Count == 1) return lines[0];

            var random = new Random(seed ^ 0x5f3759df);
            int start = random.Next(lines.Count);
            if (!string.IsNullOrEmpty(previousLine) && string.Equals(lines[start], previousLine, StringComparison.Ordinal))
            {
                int offset = 1 + random.Next(lines.Count - 1);
                return lines[(start + offset) % lines.Count];
            }
            return lines[start];
        }
    }
}
