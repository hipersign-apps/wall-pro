// Hipersign Sign Pro 用户指南：中文内容。方括号中的英文 = 控制台上显示的按钮或标题，由 tools/guide/make-content.py 用 console/i18n/zh.json 填入。
window.GUIDE = [
{ group: '入门', icon: '🚀', topics: [
  { id: 'welcome', title: '欢迎使用 Sign Pro', minutes: 2, flow: true,
    lead: 'Sign Pro 在网页浏览器中的一个地方，把您的图片、视频、菜单、优惠和消息播放到任意数量的屏幕上。电脑上无需安装任何软件。',
    body: `<p>您店里的每块屏幕（菜单板、橱窗、前台电视）都运行着一个小小的<b>播放器</b>。播放器连接到您的 Sign Pro 帐户，播放您发送给它的一切内容。即使网络中断，它也会继续播放已存储的内容。</p>
      <p>您只需使用五个简单的基本模块。第一天并不需要全部用到：有一张图片和一块屏幕就能开始。</p>`,
    tips: [['💡', '第一次使用？请从<a href="#quickstart">10 分钟设置第一块屏幕</a>开始。它会按顺序带您把所有步骤走一遍。']] },
  { id: 'console', title: '控制台概览', minutes: 2,
    lead: '控制台就是您管理一切的网页。每个页面的样子都相同，所以只需学一次。',
    shots: [{ img: 'console', cap: '⟦Screens⟧页面，登录后看到的第一个页面。', pins: [
      '<b>产品切换器。</b>显示您正在使用的 Hipersign 产品（Sign Pro）。如果您的公司还有其他 Hipersign 产品，可以在这里切换。',
      '<b>⟦? Help⟧。</b>用您自己的话提问，立即得到答案。',
      '<b>⟦Search⟧。</b>输入文字即可找到任何页面、按钮、屏幕或播放列表。快捷键：<kbd>Ctrl</kbd> + <kbd>K</kbd>。',
      '<b>⟦Language⟧。</b>English、العربية（阿拉伯语）或简体中文。每个人可以选择自己的语言。',
      '<b>您的帐户。</b>您的姓名和角色。可打开⟦Customise menu⟧、⟦Classic look⟧、⟦Change password⟧和⟦Sign out⟧。',
      '<b>主菜单。</b>上方是 Sign Pro 的各个页面，下方是⟦Settings⟧。您只会看到您的角色允许的页面。',
      '<b>⟦Alert…⟧</b>每个 Sign Pro 页面上的红色按钮。几秒钟内就能把紧急消息显示到您的屏幕上。'] }],
    tips: [['💡', '更喜欢旧版布局？打开帐户菜单，选择<b>⟦Classic look⟧</b>。两种外观的功能完全相同。']] },
  { id: 'quickstart', title: '10 分钟设置第一块屏幕', minutes: 10, quick: true,
    lead: '五个步骤，从空帐户到屏幕播放您自己的内容。每完成一步就勾选一下。',
    steps: [
      ['连接屏幕', '在屏幕上启动播放器。它会显示一个<b>6 位数代码</b>。在控制台中打开<b>⟦Screens⟧</b> → <b>⟦Add screen⟧</b>，输入代码和名称，然后点击<b>⟦Add screen⟧</b>。', 'add-screen', '#add-screen'],
      ['上传图片或视频', '打开<b>⟦Media library⟧</b>，点击<b>⟦Upload pictures, videos, PDFs or PowerPoint⟧</b>，或者直接把文件拖到页面上。', 'media', '#media'],
      ['创建播放列表', '打开<b>⟦Playlists⟧</b> → <b>⟦New playlist⟧</b>。起个名字，用<b>⟦+ From the media library⟧</b>添加文件，设置每个文件显示多少秒，然后点击<b>⟦Save⟧</b>。', 'playlist-editor', '#playlist-editor'],
      ['选择屏幕播放的内容', '回到<b>⟦Screens⟧</b>，在顶部找到<b>⟦When nothing is scheduled, every screen plays⟧</b>。选择新建的播放列表。完成：每块屏幕都会播放它。', 'screens', '#screens'],
      ['确认正在播放', '每张屏幕卡片都会显示实时画面和<b>⟦Online⟧</b>。点击卡片上的<b>⟦What\'s playing⟧ ›</b>，查看它在播放什么以及原因。', 'screen-card', '#screen-card']],
    tips: [['🎉', '这就是完整的基本流程。其他一切（计划、布局、自助终端、分组）都建立在这些步骤之上。']] }
]},
{ group: '⟦Screens⟧', icon: '🖥', topics: [
  { id: 'screens', title: '⟦Screens⟧页面', minutes: 3,
    lead: '您拥有的每块屏幕、它此刻显示的内容，以及没有计划时播放的内容。',
    shots: [{ img: 'screens', pins: [
      '<b>在线数量。</b>现在有多少块屏幕在线。绿色：全部在线。琥珀色：部分在线。红色：全部离线。',
      '<b>默认内容。</b>没有计划时每块屏幕播放的内容。从这里开始。',
      '<b>分组。</b>只显示某个分组的屏幕。<b>⟦All⟧</b>显示所有屏幕。',
      '<b>⟦＋ New group⟧。</b>创建显示分组并勾选其中的屏幕。参见<a href="#groups">显示分组</a>。',
      '<b>屏幕卡片。</b>每块屏幕一张，带有实时画面和状态。参见<a href="#screen-card">看懂屏幕卡片</a>。',
      '<b>⟦Add screen⟧。</b>用新屏幕显示的代码把它连接进来。',
      '<b>拖放。</b>把播放列表、布局或自助终端拖到某块屏幕、某个分组或顶部栏（所有屏幕）上。会弹出一个小菜单询问您要做什么。'] }],
    more: `<h3>本页的更多按钮</h3><ul class="feat">
      <li><b>⟦Cards⟧ / ⟦List⟧</b>：屏幕少时用画面卡片，屏幕多时用紧凑列表。</li>
      <li><b>⟦Live pictures (every 30 s)⟧</b>：自动刷新卡片上的画面。</li>
      <li><b>⟦Play now…⟧</b>：立即在所有或部分屏幕上播放某些内容。参见<a href="#play-now">⟦Play now⟧</a>。</li>
      <li><b>⟦▦ Screens in step…⟧</b>：多块屏幕完全同步播放，或把一个画面分布到多块屏幕上（由独立电视组成的视频墙）。</li>
      <li><b>⟦💾 USB stick…⟧</b>：把内容放在 U 盘上，用于完全没有网络的屏幕。</li>
      <li><b>⟦📱 On your phone⟧</b>：在手机上管理屏幕、⟦Play now⟧、警报和审批。</li></ul>`,
    tips: [['💡', '在⟦List⟧视图中勾选多块屏幕即可批量修改：⟦Play now⟧、播放内容、时区、加入或移出分组、重启、更新应用。']] },
  { id: 'add-screen', title: '⟦Add a screen⟧', minutes: 4,
    lead: '连接一块屏幕大约只需一分钟：屏幕显示代码，您输入代码。',
    shots: [{ img: 'add-screen', pins: [
      '<b>⟦Code shown on the screen⟧。</b>输入屏幕显示的 6 位数字。中间有空格也没关系。',
      '<b>⟦Name⟧。</b>一个您能认出的名称，例如“前台”或“Marina · Window”。',
      '<b>⟦Groups (comma-separated, optional)⟧。</b>一个或多个分组名称，用逗号分隔。新名称会创建新分组。',
      '<b>⟦Screen mounted⟧。</b>横向，或顺时针、逆时针旋转的竖向。画面会自动为您旋转。',
      '<b>⟦Server address for the screens⟧。</b>要输入到播放器应用中的地址。使用平板或手机时，可改为扫描二维码。',
      '<b>⟦What is the screen?⟧</b>选择播放器的类型，下方的框会显示相应的步骤。',
      '<b>⟦Add screen⟧。</b>保存并连接屏幕。勾选<b>⟦Add another screen after this one⟧</b>可连续添加多块屏幕。'] }],
    steps: [
      ['在屏幕上启动播放器', '使用适合该屏幕的播放器（见下方列表）。第一次启动时，它会显示一个 6 位数代码。'],
      ['打开⟦Screens⟧ → ⟦Add screen⟧', '会打开<b>⟦Add a screen⟧</b>窗口。'],
      ['输入代码和名称', '如有需要，再添加分组和安装方向。'],
      ['点击⟦Add screen⟧', '几秒钟内屏幕就会显示内容，卡片上显示<b>⟦Online⟧</b>。']],
    more: `<h3>可使用的播放器</h3><div class="plats">
      <div><b>HS-Media Box 或其他 Android 盒子</b><span>安装 Sign Pro 播放器应用，打开后输入服务器地址。盒子通电后会自动启动。</span></div>
      <div><b>Windows 电脑</b><span>安装 Windows 播放器；它随 Windows 启动并全屏播放。</span></div>
      <div><b>Linux 电脑或树莓派</b><span>安装 Linux 播放器软件包。</span></div>
      <div><b>三星商用显示屏（Tizen）</b><span>把显示屏的 URL 启动器指向服务器地址。</span></div>
      <div><b>LG 商用显示屏（webOS）</b><span>使用显示屏自带的网页或应用启动器，填入服务器地址。</span></div>
      <div><b>BrightSign 播放器</b><span>把控制台中的 BrightSign 卡文件复制到 SD 卡。</span></div>
      <div><b>Fire TV 或 Google TV 电视棒</b><span>在电视棒上安装播放器应用。</span></div>
      <div><b>智能电视或任何浏览器</b><span>在浏览器中全屏打开服务器地址。</span></div></div>
      <p class="small">每种播放器的具体步骤，见⟦Add a screen⟧窗口中<b>⟦What is the screen?⟧</b>下方的框。</p>`,
    tips: [['⏱', '代码有效期为 30 分钟。过期后，屏幕会自动显示新代码。'], ['🔒', '每块屏幕配对时都会获得自己的密钥。在控制台中移除屏幕会立即切断它。']] },
  { id: 'screen-card', title: '看懂屏幕卡片', minutes: 3,
    lead: '每张卡片让您一眼就能看出屏幕是否正常，以及它在做什么。',
    shots: [{ img: 'screen-card', pins: [
      '<b>实时画面。</b>屏幕此刻显示的内容。',
      '<b>⟦Status⟧。</b><b>⟦Online⟧</b>、<b>⟦Offline⟧</b>或<b>⟦Off hours⟧</b>（在屏幕的开关机时间之外）。',
      '<b>显示内容。</b>正在播放的文件，以及播放列表或布局。',
      '<b>⟦What\'s playing⟧ ›</b>打开屏幕的播放安排：播放什么、为什么播放（计划条目、⟦Play now⟧、默认内容），以及接下来播放什么。',
      '<b>分组。</b>这块屏幕所属的分组。',
      '<b>⟦Plays when nothing is scheduled⟧。</b>这块屏幕自己的默认内容。保持为<b>⟦the default for all screens⟧</b>，即跟随页面顶部的设置。',
      '<b>⟦Play now…⟧</b>立即在这块屏幕上播放某些内容。',
      '<b>⟦⋯ More⟧。</b>这块屏幕的所有其他操作（见下文）。'] },
      { img: 'screen-more', cap: '屏幕的⟦⋯ More⟧菜单。', pins: ['<b>⟦⋯ More⟧</b>菜单。'] }],
    more: `<h3>⟦⋯ More⟧菜单的功能</h3><ul class="feat">
      <li><b>⟦Screenshot⟧</b>：让屏幕重新截取一张当前画面。</li>
      <li><b>⟦Identify⟧</b>：屏幕显示自己的名称 10 秒，让您知道是哪一块。</li>
      <li><b>⟦Settings⟧</b>：名称、分组、安装方向、开关机时间、音量、每日重启、备注。</li>
      <li><b>⟦Restart player⟧</b>：重新启动播放器（盒子本身保持开机）。</li>
      <li><b>⟦Log⟧</b>：播放器最近的消息，便于技术支持。</li>
      <li><b>⟦Clean up storage⟧</b>：删除屏幕不再需要的文件。</li>
      <li><b>⟦Remove⟧</b>：把屏幕与您的帐户断开。</li></ul>` },
  { id: 'groups', title: '显示分组', minutes: 3,
    lead: '分组让您把多块屏幕当作一块来管理：“所有菜单板”、“Marina 分店”、“大堂屏幕”。',
    shots: [{ img: 'new-group', cap: '⟦Screens⟧ → ⟦＋ New group⟧', pins: [
      '<b>⟦Group name⟧。</b>例如“高知分店”或“菜单板”。',
      '<b>⟦Screens in it⟧。</b>勾选屏幕。可以搜索列表，或使用<b>⟦Tick all shown⟧</b>和<b>⟦Untick all⟧</b>。',
      '<b>没有计划时这些屏幕播放的内容（可选）。</b>保持不变，或为整个分组设置自己的默认内容。',
      '<b>⟦Make group⟧。</b>创建分组。您也可以现在创建一个空分组，等配对屏幕时再把屏幕加进去。'] }],
    steps: [
      ['打开⟦Screens⟧，点击⟦＋ New group⟧', '它位于屏幕列表上方的分组名称旁边。'],
      ['命名并勾选屏幕', '一块屏幕可以属于多个分组。'],
      ['点击⟦Make group⟧', '分组会出现在列表上方。点击它，只看该分组的屏幕。'],
      ['使用分组', '在计划条目、警报或⟦Play now⟧中选择该分组，或把内容拖到分组名称上，在其所有屏幕上播放。']],
    more: `<h3>修改或删除分组</h3><p>点击列表上方的分组名称，再点击<b>⟦⚙ Group…⟧</b>。在这里可以重命名（新名称会用于所有地方：它的屏幕、计划、警报、广告和用户）、修改其中的屏幕，或<b>⟦Delete group⟧</b>。删除分组不会删除屏幕；屏幕只是离开该分组。</p>
      <p>其他方法：在<b>⟦Add a screen⟧</b>或屏幕的<b>⟦Settings⟧</b>中输入分组名称，或在⟦List⟧视图中勾选屏幕后使用<b>⟦Add to group…⟧</b>。</p>`,
    tips: [['🛡', '仍被计划或警报使用的分组不能删除，以免内容意外回落到所有屏幕。请先修改那些设置。'], ['👥', '您可以只给某人部分分组（例如分店经理）。这样他只能看到和控制这些屏幕。参见<a href="#users">⟦Users and access⟧</a>。']] },
  { id: 'play-now', title: '⟦Play now⟧', minutes: 2,
    lead: '立即在屏幕上播放某些内容，覆盖计划，持续时间由您决定。之后计划会自动继续。',
    shots: [{ img: 'play-now', pins: [
      '<b>⟦Play⟧。</b>选择一个布局或播放列表。',
      '<b>⟦For⟧。</b>持续多久：例如 1 小时或 4 小时。',
      '<b>⟦Screens⟧。</b>所有屏幕，或您选择的屏幕和分组。',
      '<b>⟦Play now⟧。</b>立即开始。'] }],
    steps: [['点击⟦Play now…⟧', '在⟦Screens⟧页面（所有屏幕）或某块屏幕的卡片上。'], ['选择内容和时长', ''], ['点击⟦Play now⟧', '⟦Screens⟧页面顶部的横条会显示正在播放的内容，并带有<b>⟦Stop⟧</b>按钮。']],
    tips: [['💡', '在同一批屏幕上再次立即播放会替换之前的播放。<b>⟦Undo⟧</b>可恢复之前的播放。'], ['🖱', '更快的方法：从拖放面板把播放列表拖到屏幕或分组上，然后选择⟦Play now⟧。']] },
  { id: 'emergency', title: '紧急警报（⟦Alert…⟧）', minutes: 2,
    lead: '红色的⟦Alert…⟧按钮会在 5 秒内把消息显示在所选屏幕的所有内容之上，直到您清除它。',
    shots: [{ img: 'emergency', pins: [
      '<b>⟦Message⟧。</b>直接输入，或点击上方现成的消息（⟦Fire alarm⟧、⟦Evacuate now⟧、⟦Fire drill in progress⟧…）。',
      '<b>⟦Kind⟧。</b>⟦Emergency (red, blinking)⟧、⟦Warning (amber)⟧或⟦Notice (blue)⟧。旁边可选择：整个屏幕或横条。',
      '<b>⟦Send alert⟧。</b>立即发出。'] }],
    steps: [['点击⟦Alert…⟧（红色，位于任何 Sign Pro 页面的右上角）', ''], ['选择现成消息或输入自己的消息', ''], ['选择类型、在屏幕上的位置以及哪些屏幕', '设置<b>⟦Take it down after, minutes (0 = when cleared)⟧</b>的分钟数，或填 0 表示一直显示，直到您清除。'], ['点击⟦Send alert⟧', '要结束警报，在⟦Screens⟧页面显示的警报上点击<b>⟦Clear⟧</b>。']],
    tips: [['⚠', '不要把它与菜单中的<b>⟦Alerts⟧</b>页面混淆。那个页面用于在屏幕离线或过热时通知您。参见<a href="#alerts">屏幕警报</a>。'], ['📡', '<b>来自官方信息源的自动警报（CAP）</b>可以自动显示政府发布的警告（天气、民防）。']] }
]},
{ group: '内容', icon: '🎨', topics: [
  { id: 'media', title: '⟦Media library⟧', minutes: 3,
    lead: '您所有的图片、视频、PDF 和 PowerPoint 文件，按文件夹整理，可直接用于播放列表。',
    shots: [{ img: 'media', pins: [
      '<b>⟦Upload pictures, videos, PDFs or PowerPoint⟧。</b>可一次上传多个文件。',
      '<b>⟦✨ AI picture⟧。</b>用一句话生成图片（帐户开通 AI 图片服务时可用）。',
      '<b>拖放区域。</b>或者直接把文件从电脑拖到页面上。',
      '<b>搜索和筛选。</b>按名称、文件夹或标签；只看图片、视频或 PDF。',
      '<b>文件夹。</b>点击即可打开。',
      '<b>⟦New folder⟧。</b>也可以把文件拖到文件夹上，直接上传到其中。'] },
      { img: 'media-folder', cap: '文件夹内部：每个文件都显示使用位置、标签，以及⟦Edit⟧和⟦Delete⟧。', pins: [] }],
    more: `<ul class="feat"><li><b>⟦Tags (comma-separated)⟧</b>（例如“冬季”、“早餐”）帮助您查找文件，也让报告能按广告主汇总文件。</li>
      <li><b>⟦Expiry date⟧</b>：文件在最后一天之后自动停止播放，非常适合促销优惠。</li>
      <li>摘要行会显示有多少文件<b>没有在任何地方使用</b>，方便您整理。</li>
      <li>PowerPoint 和 PDF 文件会按每页一张幻灯片转换。</li></ul>` },
  { id: 'playlists', title: '⟦Playlists⟧', minutes: 2,
    lead: '播放列表是依次显示的内容清单：图片、视频、网页、设计的幻灯片和小组件。',
    shots: [{ img: 'playlists', pins: [
      '<b>⟦New playlist⟧。</b>新建一个空的播放列表。',
      '<b>⟦All⟧ / ⟦In use⟧ / ⟦Not used⟧。</b>筛选卡片。另外还有搜索框和排序方式。',
      '<b>播放列表卡片。</b>显示第一张图片、项目数量和总时长，以及使用位置（“⟦In use⟧”）。',
      '<b>⟦Edit⟧。</b>旁边是<b>⟦Play now⟧</b>，在<b>⟦⋯ More⟧</b>下有：⟦Preview⟧、⟦Copy⟧、⟦Delete⟧。',
      '<b>⟦Brand kit⟧。</b>您的标志、颜色和字体，供所有设计的幻灯片使用。'] }] },
  { id: 'playlist-editor', title: '编辑播放列表', minutes: 4,
    lead: '添加项目，排好顺序，设置每个项目显示多久。然后保存。',
    shots: [{ img: 'playlist-editor', pins: [
      '<b>⟦Name⟧。</b>勾选<b>⟦Shuffle (random order)⟧</b>可随机顺序播放。',
      '<b>⋮⋮ 拖动以排序。</b>或使用 ↑ ↓ 箭头。',
      '<b>⟦Seconds⟧。</b>该项目显示多久。视频会播放到结束。',
      '<b>出现方式。</b>⟦Fade⟧等效果。旁边是画面如何适应屏幕。',
      '<b>📅 ⟦Always⟧。</b>把项目限制在某些日期、时段或日子播放。<b>⚡ ⟦Rule…⟧</b>只在满足条件时播放。',
      '<b>✕</b>移除该项目。',
      '<b>添加内容。</b>⟦Upload files⟧、⟦✎ Design a slide⟧、⟦+ Widget⟧、⟦+ From the media library⟧、⟦+ Text slide⟧、⟦+ Web page⟧、⟦+ Canva design⟧、⟦📢 Ad break⟧、⟦🔴 Live input⟧、⟦+ Another playlist⟧。',
      '<b>⟦Save⟧。</b>或点击<b>⟦Save and preview⟧</b>查看播放效果。'] }],
    steps: [['打开⟦Playlists⟧ → ⟦New playlist⟧（或⟦Edit⟧）', ''], ['用底部的按钮添加项目', '或把项目从拖放栏拖到列表中。'], ['排好顺序并设置秒数', '可以一次设置所有图片和幻灯片的时长：输入秒数（例如 10），然后点击旁边的应用按钮。'], ['点击⟦Save⟧', '播放该列表的屏幕会在大约 30 秒内更新。']],
    tips: [['📷', '<b>⟦Proof photo⟧</b>会让屏幕在每次播放该项目时拍一张照片，作为给广告主的证明。']] },
  { id: 'designer', title: '⟦Design a slide⟧', minutes: 3,
    lead: '在控制台中制作美观的幻灯片：从现成的设计开始，修改文字即可。',
    shots: [{ img: 'designer', cap: '⟦Design a slide⟧：选择一个起点。', pins: [] }, { img: 'designer-edit', cap: '幻灯片编辑器：点击文字进行修改，拖动以移动。', pins: [] }],
    steps: [['在播放列表中点击⟦✎ Design a slide⟧', ''], ['选择一张现成的幻灯片', '可按行业（零售、餐厅、办公室、医院…）和语言筛选。它们会使用您⟦Brand kit⟧中的颜色和字体。'], ['点击任意文字进行修改', '拖动元素来移动它们；侧边面板可修改颜色、大小和图片。'], ['点击⟦Done⟧', '幻灯片会添加到播放列表中。']],
    tips: [['✍', '<b>⟦✨ Write my slide⟧</b>：用一句话描述幻灯片，系统会为您写好（帐户开通 AI 写作功能时可用）。']] },
  { id: 'widgets', title: '小组件', minutes: 2,
    lead: '自动更新的实时信息：时钟、天气、新闻、倒计时、日历、社交媒体帖子等。',
    shots: [{ img: 'widgets', cap: '在播放列表中：⟦+ Widget⟧', pins: [] }],
    more: `<div class="chips">${['时钟和日期', '倒计时', '天气', '新闻资讯', 'Google 表格中的表格', 'YouTube 视频', '二维码', '叫号（排队号码）', '业务仪表板（Power BI、Looker、Grafana、Tableau）', '滚动字幕', '礼拜时间', '多种历法的日期', '汇率和金价', '日历事件', '会议室', 'Google 幻灯片或 PowerPoint', '社交媒体帖子', '生日和欢迎', '菜单板', '世界时钟', '无事故天数', '公告板', '今日日程', '天气预报'].map(x => '<span>' + x + '</span>').join('')}</div>` },
  { id: 'layouts', title: '⟦Layouts⟧', minutes: 3,
    lead: '布局把屏幕分成几个部分：例如一个主画面、底部的滚动字幕和侧边的时钟。',
    shots: [{ img: 'layouts', pins: ['<b>⟦New layout⟧。</b>选择一个起点。', '<b>布局卡片。</b>显示它的各个部分和使用位置。'] },
      { img: 'layout-new', cap: '⟦New layout⟧：选择一个起点。', pins: [] },
      { img: 'layout-editor', cap: '编辑布局：每个部分播放一个播放列表、滚动文字、时钟或文字。', pins: [] }],
    steps: [['⟦Layouts⟧ → ⟦New layout⟧', '选择一种形状：⟦Full screen⟧、主画面加滚动字幕、L 形、四等分、三栏菜单板、竖屏形状…'], ['点击某个部分', '选择它播放的内容：播放列表、滚动文字、时钟或文字。也可以把播放列表拖到该部分上。'], ['按需调整', '拖动部分可移动位置，拖动角落可调整大小。位置以百分比表示，因此布局适用于任何相同形状的屏幕。'], ['⟦Save⟧', '然后把布局设为屏幕的默认内容、放入计划条目，或通过⟦Play now⟧播放。']] },
  { id: 'kiosks', title: '⟦Touch kiosks⟧', minutes: 4,
    lead: '带大按钮的触摸屏：菜单、导览、产品目录。按钮可以打开另一页按钮、信息卡、播放列表、图片或网页。无人触摸时，自助终端会回到开始页面。',
    shots: [{ img: 'kiosks', pins: ['<b>⟦New kiosk⟧。</b>从空白或现成的自助终端开始。', '<b>自助终端卡片。</b>显示它的按钮、其他页面和使用位置。', '<b>⟦Try it⟧。</b>打开自助终端，用鼠标测试。'] },
      { img: 'kiosk-new', cap: '⟦New kiosk⟧：从空白开始，或从为真实场所准备好的自助终端开始（餐厅、购物中心、酒店、医院、展厅）。', pins: [] },
      { img: 'kiosk-editor', cap: '编辑自助终端：一侧是设计，另一侧是实时预览。在预览中触摸按钮即可打开它的页面或信息卡。', pins: [] }],
    steps: [['⟦Touch kiosks⟧ → ⟦New kiosk⟧', '选择现成的自助终端，立即得到完整的演示，然后把名称、价格和链接换成您自己的。也可以从空白开始。'], ['添加按钮', '每个按钮可以打开另一页按钮、信息卡（文字、图片、价格、位置、可用手机扫描的二维码）、播放列表、图片、视频或网页。'], ['添加更多页面', '在按钮标签页中点击<b>⟦＋ New page⟧</b>，或在某个按钮的“打开…”中选择<b>⟦＋ A new page of buttons⟧</b>。访客用<b>返回</b>和<b>主页</b>按钮切换。'], ['选择外观', '现成外观、按钮样式和形状、列数、颜色、您的标志、横屏或竖屏。'], ['设置何时回到开始页面', '无人触摸若干秒之后。回去之前会先询问“还在吗？”并倒计时 10 秒。'], ['保存，然后放到触摸屏上', '设为屏幕的默认内容、放入计划，或通过⟦Play now⟧播放。']],
    tips: [['♿', '在高（竖）屏上，勾选<b>把按钮放在下半部分</b>，方便儿童和轮椅使用者触及。'], ['📊', '每次触摸按钮都会计入⟦Reports⟧，让您了解访客最常查找什么。'], ['🌐', '两种语言：从现成的自助终端开始时选择“English 和 العربية”，或设置自助终端的语言并添加打开另一个自助终端的语言按钮。无人触摸时会回到第一种语言。'], ['🔍', '大型导览：勾选<b>主页上的搜索</b>。访客可以在屏幕上的键盘上输入，在任何页面中找到任何商店、菜品或医生。']] }
]},
{ group: '⟦Schedule⟧', icon: '📅', topics: [
  { id: 'schedule', title: '⟦Schedule⟧', minutes: 4,
    lead: '在哪些屏幕、哪些日子、哪些时段播放什么。其余一切都是自动的。',
    shots: [{ img: 'schedule', pins: [
      '<b>⟦Week⟧、⟦Month⟧或⟦List⟧。</b>', '<b>⟦Today⟧、‹ ›。</b>切换日期。', '<b>⟦Show for⟧。</b>所有屏幕，或某块屏幕、某个分组的安排。', '<b>计划条目。</b>点击即可修改。', '<b>⟦Schedule content⟧。</b>添加一个条目。', '<b>拖放。</b>把播放列表拖到某天某个时段，即可在那里安排它。'] },
      { img: 'schedule-entry', cap: '⟦Schedule content⟧', pins: [] }],
    steps: [['点击⟦Schedule content⟧', ''], ['选择播放的内容', '一个布局或播放列表，如需要再起个名字。'], ['选择播放位置', '<b>⟦Every screen⟧</b>，或<b>⟦Chosen screens and groups⟧</b>。'], ['选择播放时间', '星期几（都不勾选 = 每天）、⟦From⟧和⟦To⟧的时间、第一天和最后一天。快捷按钮：⟦Breakfast⟧、⟦Lunch⟧、⟦Evening⟧、⟦Weekdays⟧、⟦Weekend⟧…'], ['设置⟦Priority⟧并⟦Save⟧', '两个条目重叠时，优先级高的生效。']],
    more: `<h3>屏幕播放内容的先后顺序</h3><ol class="order">
      <li><b>紧急警报</b>（⟦Alert…⟧），覆盖一切。</li>
      <li><b>⟦Play now⟧</b>，在其设定的时间内。</li>
      <li><b>当前生效的计划条目</b>，优先级最高的优先。</li>
      <li><b>屏幕自己的默认内容</b>（在其卡片上）。</li>
      <li><b>⟦the default for all screens⟧</b>（⟦Screens⟧页面顶部）。</li></ol>
      <p>不确定屏幕为什么显示某个内容？点击它卡片上的<b>⟦What\'s playing⟧ ›</b>：它会告诉您是上面哪一项。</p>` }
]},
{ group: '结果与业务', icon: '📈', topics: [
  { id: 'reports', title: '⟦Reports⟧（⟦Proof of play⟧）', minutes: 2,
    lead: '播放了什么、在哪里、多少次、多长时间，以及每块屏幕的在线时间比例。',
    shots: [{ img: 'reports', pins: ['<b>日期。</b>今天、最近 7、30 或 90 天，或自定义日期。', '<b>筛选。</b>所有屏幕或部分屏幕、内容名称、广告活动。', '<b>数据。</b>播放次数、播放时长、播放过的屏幕、在线屏幕、证明照片。'] }],
    more: `<ul class="feat"><li>第一行用文字总结：播放最多的内容和最繁忙的屏幕。</li><li><b>⟦CSV⟧</b>和<b>⟦Print / save as PDF⟧</b>，用于存档或提供给广告主。</li><li><b>⟦✉ Weekly email⟧</b>每周自动发送报告。</li><li><b>⟦By hour of the day⟧</b>显示内容在哪些时段播放最多。</li></ul>` },
  { id: 'alerts', title: '屏幕警报', minutes: 2,
    lead: '屏幕离线、存储将满或过热时，在顾客发现之前通过电子邮件或 WhatsApp 通知您。',
    shots: [{ img: 'alerts', pins: ['<b>屏幕需要关注时通知下列人员。</b>勾选以开启警报。', '<b>限值。</b>离线超过 N 分钟、存储低于 N MB、温度高于 N °C。也可选择在恢复在线时通知。', '<b>⟦Who hears about it⟧。</b>姓名、电子邮件、WhatsApp 号码，对于分店经理，还可以只限他们的屏幕分组。', '<b>⟦WhatsApp gateway⟧。</b>WhatsApp 服务商提供的发送地址。'] }],
    tips: [['✉', '发送邮件需要邮件服务器，在⟦System⟧ → ⟦Alerts⟧中设置。云帐户由 Hipersign 为您设置好。']] },
  { id: 'approvals', title: '⟦Approvals⟧', minutes: 2,
    lead: '如果您希望有人把关：编辑者发布的内容需要审批人同意后才生效。',
    shots: [{ img: 'approvals', pins: ['<b>编辑者发布的内容需等待审批。</b>勾选以开启。', '<b>⟦Waiting⟧。</b>等待决定的更改，可⟦Approve⟧或⟦Turn down…⟧。'] }],
    more: `<p>开启后，计划条目、⟦Play now⟧、没有计划时屏幕播放的内容，以及正在屏幕上播放的播放列表和布局的更改，都要等管理员或审批人批准。新建的播放列表和布局、草稿以及紧急警报永远不需要等待。</p><p>在<a href="#users">⟦Users and access⟧</a>中设置审批人：勾选<b>⟦May approve what others publish⟧</b>。</p>` },
  { id: 'ads', title: '⟦Ad sales⟧', minutes: 3,
    lead: '出售屏幕上的广告位：广告主、预订到广告时段的广告活动、价目表、播放证明和发票。',
    shots: [{ img: 'ads', pins: ['<b>数据。</b>正在播出、等待审批、已预订、广告主。', '<b>标签页。</b>⟦Campaigns⟧、⟦Booking calendar⟧、⟦Advertisers⟧、⟦Invoices⟧，以及广告时段和价格。', '<b>⟦Book a campaign⟧。</b>广告主、文件、时段、日期和屏幕；价格会自动计算。', '<b>广告活动。</b>它的日期、时段、屏幕、价格和状态，并附有⟦Proof of play⟧、⟦Send report⟧和⟦Invoice⟧。'] }],
    steps: [['在承载广告的播放列表中放入⟦📢 Ad break⟧', '每个广告时段有若干个档位。'], ['添加广告主', ''], ['⟦Book a campaign⟧', '⟦Booking calendar⟧会显示哪些屏幕和日期还有空余档位。'], ['广告活动结束后', '从该活动的行中发送播放证明报告和发票。']] }
]},
{ group: '⟦Settings⟧', icon: '⚙', topics: [
  { id: 'users', title: '⟦Users and access⟧', minutes: 3,
    lead: '谁可以登录，以及每个人可以做什么。',
    shots: [{ img: 'users', pins: ['<b>⟦Add user⟧。</b>', '<b>人员。</b>姓名、登录名、角色、权限、最后登录、状态。可⟦Edit⟧或⟦Delete⟧。', '<b>⟦Menus for roles⟧。</b>每个角色能看到哪些页面，以及顺序。', '<b>登录。</b>所有人的两步登录、公司目录、单点登录、密码规则。'] },
      { img: 'add-user', cap: '⟦Add user⟧', pins: [] }],
    more: `<h3>角色</h3><div class="roles"><div><b>⟦Operator⟧</b><span>查看屏幕、报告和日志，可以发送紧急警报。不能修改内容。</span></div><div><b>⟦Editor⟧</b><span>创建和修改内容：媒体、播放列表、布局、自助终端、计划、⟦Play now⟧和屏幕。</span></div><div><b>⟦Administrator⟧</b><span>所有权限，包括用户和设置。</span></div></div>
      <p><b>⟦Sign Pro screens⟧</b>：留空表示所有屏幕，或输入分组名称，创建只能看到这些屏幕的分店经理。<b>⟦May approve what others publish⟧</b>让此人成为审批人。</p>`,
    tips: [['🔐', '每个人都可以在帐户菜单中修改自己的密码。<b>⟦Set up my two-step sign-in⟧</b>会添加一个手机应用生成的验证码。']] },
  { id: 'licence', title: '许可证与功能', minutes: 1,
    lead: '您的许可证包含什么、哪些是额外的，以及试用期还剩多久。',
    shots: [{ img: 'licence', pins: ['<b>您的许可证。</b>客户、⟦Machine ID⟧、许可证密钥、供应商。', '<b>⟦Request a quote⟧</b>：对未包含的功能申请报价。', '<b>⟦Print / PDF⟧</b>：用于存档。'] }] },
  { id: 'eventlog', title: '⟦Event log⟧', minutes: 1,
    lead: '人员、计划、控制系统和系统本身所做的每一项更改。回答“谁在什么时候改了这个？”',
    shots: [{ img: 'eventlog', pins: ['<b>⟦Search⟧</b>名称或关键词。', '<b>⟦Category⟧</b>缩小列表范围。', '<b>⟦Download CSV⟧</b>保存一份副本。'] }] },
  { id: 'system', title: '⟦System⟧', minutes: 2,
    lead: '整个安装：更新、默认语言、许可证、时钟和检查。',
    shots: [{ img: 'system', pins: ['<b>需要留意的事项。</b>⟦Diagnose⟧会检查系统并列出需要留意的事项，每项都有⟦Open⟧按钮。', '<b>⟦Language⟧。</b>新用户和屏幕欢迎页的默认语言。', '<b>⟦Licence⟧。</b>试用天数、⟦Machine ID⟧以及此帐户中的产品。'] }],
    tips: [['☁', '在 Sign Pro 云端，Hipersign 会为您保持帐户最新：新版本会自动到达，您的屏幕也会从这里获得新的播放器应用。']] },
  { id: 'api', title: 'API 与控制', minutes: 1,
    lead: '用于中控面板和您自己的软件。大多数用户永远不需要这个页面。',
    shots: [{ img: 'api', cap: '命令控制台和现成示例。（此图中隐藏了 API 密钥。）', pins: [] }],
    tips: [['🔑', '请妥善保管 API 密钥：它拥有完全控制权。Webhook 会在发生事件时通知其他系统（您的 ERP、服务台、Teams、Slack）。']] },
  { id: 'simulator', title: '用模拟器试用全部功能', minutes: 3,
    lead: '无需屏幕、播放器、摄像机或门牌即可看到每个产品的运行效果：虚拟设备就在控制台中运行。适合演示、培训，以及在更改发送到真实屏幕之前先行试用。',
    shots: [{ img: 'simulator', cap: '模拟器：一侧是虚拟屏幕，旁边是控制台。', pins: [] }],
    body: `<p>管理员可从账户菜单打开：<b>⟦🧪 Simulator⟧</b>。它会在新标签页中打开，每个产品各有一个标签：</p>
      <ul><li><b>⟦🧱 Wall Pro⟧</b>：页面即成为拼接墙。<b>⟦＋ Demo cameras, laptop and layouts⟧</b> 会添加模拟摄像机、一台笔记本电脑和两个布局；在控制台中更改布局和窗口，会立即显示出来。</li>
      <li><b>⟦🖥 Sign Pro⟧</b>：添加虚拟屏幕（电视、竖屏立牌、触摸自助终端、菜单板）。它们会立即配对，并播放您发送的一切：排程、立即播放、警报、自助终端和组。在触摸自助终端上用鼠标代替手指；<b>⟦↻ Turn⟧</b> 可切换竖屏和横屏。</li>
      <li><b>⟦🎥 Meet Pro⟧</b>：虚拟拼接墙上的会议室、会议室代码、共享页面和会议室控制页面。</li>
      <li><b>⟦📅 Book Pro⟧</b>：演示会议室上的虚拟门牌，带有今天的会议。可立即预订、提前结束会议，并查看忙碌和空闲的颜色。</li></ul>
      <p><b>⟦⇆ Console beside⟧</b> 会在虚拟设备旁边显示控制台，让您看到每个更改的发生。</p>`,
    tips: [['🧪', '模拟器创建的所有内容都带有 🧪 标记，不占用您的许可证，也永远不会到达您的真实屏幕。<b>⟦Remove everything the simulator made⟧</b> 只会删除这些内容。'], ['🔌', '真实的拼接墙引擎始终优先：一旦连接，虚拟拼接墙会自动让位。']] },
  { id: 'help', title: '帮助、搜索和您的帐户', minutes: 1,
    lead: '始终位于页面顶部的三个助手。',
    shots: [{ img: 'help', cap: '⟦? Help⟧：用您自己的话提问。', pins: [] }, { img: 'search', cap: '⟦Search⟧（Ctrl K）：输入您想做的事，按回车键。', pins: [] }, { img: 'account', cap: '您的帐户菜单。', pins: [] }] }
]},
{ group: '参考', icon: '📚', topics: [
  { id: 'troubleshooting', title: '故障排除', minutes: 3, lead: '新用户最常问的问题，附有答案和点击位置。', faq: [
    ['屏幕显示⟦Offline⟧', '检查屏幕的电源和网络。卡片上的<b>⟦Last seen⟧</b>告诉您它最后一次连接的时间。如果离线超过几分钟，请重启盒子。离线期间，屏幕会继续播放已存储的内容。'],
    ['屏幕显示了错误的内容', '点击它卡片上的<b>⟦What\'s playing⟧ ›</b>。它会告诉您原因是警报、⟦Play now⟧、计划条目还是默认内容。停止⟦Play now⟧或修改相应条目。'],
    ['我修改了播放列表，但屏幕没有变化', '屏幕大约在 30 秒内获取更改。如果开启了⟦Approvals⟧，更改可能正在等待审批人（⟦Approvals⟧页面）。'],
    ['屏幕上的代码不被接受', '代码有效期为 30 分钟；过期后屏幕会显示新代码。请按显示的样子准确输入 6 位数字。'],
    ['视频无法播放', '尽量使用 MP4（H.264）格式。过大或不常见的文件对小型盒子来说可能太重。查看⟦⋯ More⟧下该屏幕的<b>⟦Log⟧</b>。'],
    ['屏幕存储已满', '⟦⋯ More⟧ → <b>⟦Clean up storage⟧</b>会删除不再需要的文件。同时也从⟦Media library⟧中删除未使用的文件。'],
    ['两个计划条目重叠', '⟦Priority⟧高的条目播放；优先级相同时，最新的条目播放。在⟦Schedule⟧页面使用<b>⟦Show for⟧</b>查看某块屏幕的安排。'],
    ['菜单中看不到某个页面', '您的角色或许可证不包含该页面。请询问您的管理员。'],
    ['我需要 Hipersign 的帮助', '先使用<b>⟦? Help⟧</b>。如需技术支持：⟦System⟧ → ⟦Diagnose⟧ → 下载诊断文件并发送给 Hipersign 支持团队。文件中永远不会包含密码和密钥。']] },
  { id: 'glossary', title: 'Sign Pro 常用词语', minutes: 2, lead: '控制台中遇到的每个词，每个一句话解释。', glossary: [
    ['屏幕（播放器）', '装有播放器、连接到您帐户的显示屏。'], ['配对代码', '新屏幕显示的 6 位数代码，在⟦Add a screen⟧中输入。'], ['显示分组', '一组有名称的屏幕，可以一起选择。'],
    ['⟦Media⟧', '您的图片、视频、PDF 和 PowerPoint 文件。'], ['⟦Playlist⟧', '依次显示的项目。'], ['项目', '播放列表中的一项：图片、视频、幻灯片、网页、小组件。'],
    ['⟦Layout⟧', '分成几个部分的屏幕，每个部分播放某些内容。'], ['区域（部分）', '布局中的一个区域。'], ['触摸自助终端', '带有按钮、可打开内容的触摸屏。'],
    ['默认内容', '没有计划时播放的内容，可针对所有屏幕或一块屏幕。'], ['计划条目', '设置在某些屏幕、某些时间播放的内容。'], ['⟦Priority⟧', '两个条目重叠时哪个生效：高的生效。'],
    ['⟦Play now⟧', '立即播放、覆盖计划、持续设定时间的内容。'], ['紧急警报', '通过红色⟦Alert…⟧按钮发出、显示在一切内容之上的消息。'], ['屏幕警报', '屏幕离线、存储将满或过热时发给您的消息。'],
    ['⟦Proof of play⟧', '记录在何时何地播放了什么（⟦Reports⟧）。'], ['⟦📢 Ad break⟧', '播放列表中带有档位的项目，由广告主的广告活动填充。'], ['⟦Brand kit⟧', '用于设计幻灯片的标志、颜色和字体。'],
    ['⟦Widget⟧', '时钟、天气或新闻等实时项目。'], ['审批人', '可以批准编辑者所发布内容的人。'], ['Sign Pro 云端', '由 Hipersign 为您在云端运行的 Sign Pro。']] }
]}];
