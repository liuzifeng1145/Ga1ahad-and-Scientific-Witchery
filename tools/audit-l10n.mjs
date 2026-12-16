// GASW 0.5 localization audit: Android string resource parity + hardcoded Chinese,
// plus a rough PC console scan. Run: node tools/audit-l10n.mjs
import fs from 'node:fs';
import path from 'node:path';

const root = path.resolve('.');
const androidRes = path.join(root, 'apps/android/app/src/main/res');
const locales = ['values', 'values-en', 'values-ja', 'values-zh-rTW', 'values-zh-rHK'];
const zhRe = /[\u4e00-\u9fff]/g;

// Simplified-only Chinese characters (non-exhaustive, curated for this app) used to
// verify that the Traditional Chinese locales are not mixed with simplified text.
// Native language names (lang_name_*, e.g. 简体中文) are exempt: they stay in their own script.
const simpOnly = new Set([...'爱碍袄坝办帮绑宝报备贝钡狈惫辈边变辩辫标鳖别宾滨饼并拨钵铂补财参蚕残惭惨灿仓沧舱层搀谗馋缠忏偿厂场尝长肠闯创锤纯词辞聪丛凑窜错达带贷担单胆弹当挡党荡档导岛祷灯邓敌涤递缔点垫电淀钓调叠钉顶订东动冻栋独读赌镀断缎队对吨顿夺堕鹅额恶饿儿尔饵贰发罚阀矾烦范贩饭访纺飞废费纷坟奋愤粪丰风枫疯锋凤肤辐抚辅赋复负妇该钙盖干赶冈刚钢纲岗个给巩沟构购够顾剐挂关观馆惯贯广归龟规柜国过汉号轰后壶护沪户华画划话怀坏欢环还换唤痪黄谎挥辉毁汇会讳诲绘贿秽浑伙获货祸击机积绩级极挤几剂济计记纪际继价驾歼监坚笺间艰检拣捡简俭减荐槛鉴践贱见键舰剑饯渐溅涧将浆蒋桨奖讲酱胶浇骄娇搅铰矫觉较轿阶节洁结诫届紧锦仅谨进晋烬尽劲荆惊经颈镜竞净旧驹举据剧惧锯卷决绝骏开凯慨壳课垦恳库夸块亏扩阔蜡腊来赖兰拦栏烂滥捞劳涝乐垒类泪离礼丽励厉历隶联莲连怜炼练粮两辆疗辽猎临邻灵龄岭领刘浏龙聋笼垄拢陇楼娄搂篓芦卢颅炉陆录驴吕铝屡缕虑滤绿峦挛孪滦乱抡轮伦沦纶论萝罗逻锣箩骡妈马玛码骂吗买迈麦卖脉蛮馒满猫锚贸么没镁门闷们梦弥谜觅绵缅庙灭悯闽鸣铭谬谋亩钠纳难挠脑恼闹馁内拟腻酿鸟聂镊镍宁拧泞钮纽农浓脓疟欧鸥殴呕沤盘庞赔喷鹏骗飘频贫苹凭评泼颇铺扑仆朴谱齐骑岂启气弃讫牵铅迁签谦钱钳浅谴堑枪呛墙蔷抢锹桥侨窍窃亲钦氢轻倾顷请庆穷琼区驱趋权劝却确让扰绕热认韧荣绒软锐闰润洒萨鳃赛伞丧扫涩杀纱筛晒删闪陕赡伤赏烧绍赊摄慑设绅审婶肾渗声绳胜圣师狮湿诗时蚀实识驶势适释饰视试寿兽枢输书赎属术树竖帅双谁税顺说硕烁丝饲耸怂颂讼诵苏诉肃虽随岁孙损缩琐锁态摊贪瘫滩坛谈叹汤烫涛讨腾题体屉条贴铁听厅铜统头图涂团颓蜕脱鸵驮椭洼袜弯湾顽万网韦违围为维伟伪纬谓卫温闻纹稳问瓮挝蜗涡窝卧呜钨乌污诬无芜吴坞雾务误锡牺袭习铣戏细虾侠峡狭辖厦吓鲜纤咸贤衔闲显险现献县馅羡宪陷线厢镶乡详响项萧硝销削晓啸蝎协挟携胁谐写泻谢锌衅兴汹锈绣虚嘘须许叙绪续轩悬选癣绚学勋询寻驯训讯逊压鸦鸭哑亚讶阉烟盐严颜阎艳厌砚彦谚验鸯秧杨扬疡阳氧痒养样谣摇遥瑶药爷页业叶医铱颐遗仪蚁艺亿忆义议诣译异阴银饮隐樱婴鹰应缨莹萤营荧蝇赢颖哟拥佣踊痈咏涌优忧邮铀犹游诱于舆余鱼渔娱与屿语吁御狱誉预驭鸳渊辕园员圆缘远愿约跃钥岳阅悦云郧匀陨运蕴韵杂灾载攒暂赞赃脏凿枣蚤灶责择则泽贼赠扎札轧闸铡诈斋债毡盏斩辗崭栈战绽张涨帐账胀赵诏折辙锗这浙贞针侦诊枕阵挣睁狰争帧症郑证织职执纸挚掷帜质滞钟终种肿众皱骤朱株诸猪诛烛嘱瞩贮铸筑驻专砖转赚妆装壮状锥赘坠缀谆准浊兹资渍综总纵邹组钻缓数']);

function readStrings(locale) {
  const p = path.join(androidRes, locale, 'strings.xml');
  if (!fs.existsSync(p)) return null;
  const xml = fs.readFileSync(p, 'utf8');
  const map = new Map();
  for (const m of xml.matchAll(/<string\s+name="([^"]+)"[^>]*>([\s\S]*?)<\/string>/g)) map.set(m[1], m[2]);
  return map;
}

const maps = Object.fromEntries(locales.map(l => [l, readStrings(l)]));
const allKeys = new Set();
for (const m of Object.values(maps)) if (m) for (const k of m.keys()) allKeys.add(k);

const keyReport = {};
for (const l of locales) {
  const m = maps[l];
  if (!m) { keyReport[l] = { keys: 0, missing: allKeys.size }; continue; }
  keyReport[l] = { keys: m.size, missing: [...allKeys].filter(k => !m.has(k)).length };
}

function stripComments(s) {
  return s.replace(/\/\*[\s\S]*?\*\//g, '').replace(/(^|[^:])\/\/.*$/gm, '$1');
}

const ktDir = path.join(root, 'apps/android/app/src/main/java');
const ktFiles = [];
(function walk(d) {
  for (const e of fs.readdirSync(d, { withFileTypes: true })) {
    const p = path.join(d, e.name);
    if (e.isDirectory()) walk(p);
    else if (e.name.endsWith('.kt')) ktFiles.push(p);
  }
})(ktDir);

const hard = [];
let hardTotal = 0;
for (const f of ktFiles) {
  const s = stripComments(fs.readFileSync(f, 'utf8'));
  const m = s.match(zhRe);
  if (m && m.length) {
    hardTotal += m.length;
    hard.push({ file: path.relative(root, f).replace(/\\/g, '/'), matches: m.length });
  }
}
hard.sort((a, b) => b.matches - a.matches);

const hantLocales = ['values-zh-rTW', 'values-zh-rHK'];
const hantHits = [];
for (const l of hantLocales) {
  const m = maps[l];
  if (!m) continue;
  for (const [key, value] of m) {
    if (key.startsWith('lang_name_')) continue;
    const chars = [...new Set([...value].filter(ch => simpOnly.has(ch)))];
    if (chars.length) hantHits.push({ locale: l, key, chars: chars.join('') });
  }
}
const hantReport = {
  simplifiedCharacters: Object.fromEntries(hantLocales.map(l => [l, hantHits.filter(h => h.locale === l).length])),
  hits: hantHits,
};

const pcFiles = ['apps/windows-agent/web/index.html', 'apps/windows-agent/web/app.js', 'apps/windows-agent/web/i18n.js'];
const pc = pcFiles.map(p => {
  const s = fs.readFileSync(path.join(root, p), 'utf8');
  return { file: p, chinese: (s.match(zhRe) || []).length };
});

const report = {
  android: { locales: keyReport, hardcodedChinese: hardTotal, topFiles: hard.slice(0, 10), zhHant: hantReport },
  pc: { files: pc },
  generatedAt: new Date().toISOString(),
};
console.log(JSON.stringify(report, null, 2));
