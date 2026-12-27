// Hipersign Meet Pro 用户指南：简体中文。特殊括号中的英文 = 控制台上显示的按钮名称，由 tools/guide/make-content.py 从 console/i18n/zh.json 填入。
window.GUIDE = [
{ group: '入门', icon: '🚀', topics: [
  { id: 'welcome', title: '欢迎使用 Meet Pro', minutes: 2, flow: true,
    lead: 'Meet Pro 负责管理会议室：访客无需线缆即可投屏，会议室屏幕自动切换，会议桌上的触摸面板控制整个会议室，会议室日历显示在门口和屏幕上。',
    body: `<p><b>会议室电脑</b>（Hipersign 控制器或其他运行 Pro Suite 的电脑）连接会议室的屏幕、摄像机、麦克风和扬声器。它把大家分享的内容、会议室摄像机、电脑和网页排列显示在屏幕上。您在<b>控制台</b>（一个网页）中进行设置，因此您自己的电脑上无需安装任何软件。</p>
      <p>参会者永远不需要控制台。他们走进会议室，看一眼欢迎屏幕上的<b>投屏码</b>，就可以从笔记本或手机投屏。会议桌上的<b>触摸面板</b>可切换布局、调节声音和灯光，并结束会议。</p>`,
    shots: [{ img: 'welcome', cap: '访客走进会议室时看到的欢迎屏幕：会议室名称、下一场会议、访客 Wi-Fi，以及投屏地址和投屏码。', pins: [] }],
    tips: [['💡', '第一次使用？从 <a href="#quickstart">10 分钟搭好会议室</a> 开始，按顺序把所有内容走一遍。'],
      ['🧪', '还没有连接屏幕？管理员可以从帐户菜单打开<b>模拟器</b>：它在浏览器标签页中画出会议室屏幕，并带有演示摄像机和笔记本，您可以用它练习本指南中的所有操作。']] },
  { id: 'quickstart', title: '10 分钟搭好会议室', minutes: 10, quick: true,
    lead: '五个步骤，把一台新的会议室电脑变成大家可以投屏的会议室。每完成一步就打个勾。',
    steps: [
      ['登录', '在 Chrome 或 Edge 中打开会议室电脑的地址并登录，第一次登录时设置您自己的密码。', 'signin', '#signin'],
      ['命名会议室', '打开<b>⟦Room & sharing⟧</b>，输入会议室名称、欢迎语和访客 Wi-Fi 名称，选择会议室摄像机和笔记本线缆输入，然后按<b>⟦Save⟧</b>。', 'room-settings', '#room-settings'],
      ['检查屏幕', '打开<b>⟦Displays & screen power⟧</b>，检查屏幕及其尺寸。添加屏幕电源控制，让会议室自动开关屏幕。', 'displays', '#displays'],
      ['自己投屏一次', '在同一网络的笔记本上打开欢迎屏幕上显示的地址，输入投屏码并按<b>⟦Share my screen⟧</b>。您的屏幕就会出现在会议室里。', 'share', '#share'],
      ['配对触摸面板', '在会议桌的平板上打开 <code>/panel</code>，它会显示六位数字。在控制台打开<b>⟦Touch panels & controls⟧</b> → <b>⟦Pair a panel⟧</b>，输入这六位数字。', 'panels', '#panels']],
    tips: [['🎉', '会议室已经可以使用了。日历、空闲屏幕、会议 AI 和“自带会议”都建立在此基础上。']] },
  { id: 'console', title: '控制台一览', minutes: 3,
    lead: '控制台是您设置和维护会议室的网页。每个页面的顶栏和菜单都相同，只需学一次。',
    shots: [{ img: 'console', cap: '打开了会议室页面的控制台。', pins: [
      '<b>产品切换。</b>显示您所在的 Hipersign 产品（Meet Pro）。如果这台电脑还运行 Wall Pro、Book Pro、Sign Pro、Queue Pro 或 Way Pro，可在这里切换。旁边是版本号。',
      '<b>状态。</b>绘制会议室屏幕的引擎、有信号的输入数量，以及是否插入了笔记本线缆。绿色表示正常，琥珀色需要查看。',
      '<b>⟦? Help⟧。</b>用自己的话提问，或打开本指南。',
      '<b>搜索。</b>输入文字即可找到任何页面、按钮、信号源或布局。快捷键：<kbd>Ctrl</kbd> + <kbd>K</kbd>。',
      '<b>语言。</b>English、العربية（阿拉伯语）或简体中文。每个人可自选。',
      '<b>您的帐户。</b>您的姓名和角色。可打开⟦Customise menu⟧、模拟器（管理员）、⟦Classic look⟧、⟦Change password⟧和⟦Sign out⟧。',
      '<b>主菜单。</b>上方是 Meet Pro 的页面，下方是设置。您只能看到角色允许的页面。'] }],
    tips: [['💡', '喜欢旧版界面？打开帐户菜单选择<b>⟦Classic look⟧</b>。两种外观的功能完全相同。'],
      ['🧭', '<b>⟦Customise menu⟧</b>（菜单底部）可隐藏您从不使用的页面。隐藏的页面对其他人依然可用。']] },
  { id: 'signin', title: '登录、密码和角色', minutes: 3,
    lead: '每位维护会议室的人都用自己的用户名登录，这样事件日志就能显示是谁做了什么。您能更改的内容取决于您的角色。投屏的访客不需要帐户。',
    shots: [{ img: 'signin', cap: '登录页面。', pins: ['<b>用户。</b>管理员给您的用户名。', '<b>密码。</b>您的密码。第一次登录时设置您自己的密码。', '<b>⟦Sign in⟧。</b>打开控制台。', '<b>⟦Forgot password?⟧</b>把设置新密码的链接发送到您帐户的电子邮箱。帐户没有邮箱？由管理员为您设置新密码。'] }],
    steps: [
      ['打开地址', '在会议室电脑本机上打开 <code>http://localhost:8080</code>。在其他电脑上打开 <code>http://&lt;会议室电脑名称或地址&gt;:8080</code>。Chrome 和 Edge 效果最好。'],
      ['登录', '输入用户名和密码，按<b>⟦Sign in⟧</b>。新的会议室电脑默认用户为 <b>admin</b>，密码为 <b>admin</b>。'],
      ['设置自己的密码', '第一次登录时，Meet Pro 会要求设置新密码（8 个字符或以上，除非管理员要求更长）。'],
      ['两步登录（如已开启）', '如果管理员开启了两步登录，页面还会要求输入身份验证器应用中的 6 位验证码。']],
    more: `<h3>各角色的权限</h3><table class="t"><tr><th>角色</th><th>可以做的事</th></tr>
      <tr><td><b>操作员</b></td><td>主持会议：允许演示者投屏、切换屏幕布局、开关摄像机和字幕、结束会议、预订和延长会议室。</td></tr>
      <tr><td><b>编辑</b></td><td>操作员的所有权限，以及会议室设置、信号源、布局、显示屏、触摸面板、会议室控制按钮和空闲屏幕。</td></tr>
      <tr><td><b>管理员</b></td><td>全部权限，包括日历连接、会议 AI、用户和访问权限、许可证以及系统设置。</td></tr></table>`,
    tips: [['🔒', '随时可从帐户菜单（右上角）→ <b>⟦Change password⟧</b> 修改密码。']] }
]},
{ group: '会议室', icon: '🏢', topics: [
  { id: 'room', title: '会议室页面', minutes: 4,
    lead: '概览页显示会议室此刻的情况：谁在投屏、会议、摄像机、屏幕以及今天的预订。整场会议都可以在这里主持。',
    shots: [{ img: 'room', cap: '会议中的 Boardroom：一位访客正在分享笔记本，笔记本线缆也已插入。', pins: [
      '<b>⟦Draw / whiteboard⟧、⟦Open room control⟧、⟦Show the meeting room on the wall⟧。</b>第一个打开白板，第二个打开平板用的控制页面，最后一个把欢迎屏幕重新显示到屏幕上。',
      '<b>现在。</b>有多少人在投屏、是否有会议在进行、谁在等待投屏，以及会议室的预订。',
      '<b>投屏码。</b>访客投屏时输入的 4 位数字。<b>⟦New code⟧</b>立即生成另一个；⟦End meeting⟧也会生成新码。',
      '<b>谁在投屏。</b>每位演示者、所在的屏幕以及投屏来源。<b>⟦Stop⟧</b>将其从屏幕上移除。',
      '<b>屏幕布局。</b>投屏如何铺满屏幕：⟦Automatic⟧、⟦Full screen⟧、⟦Side by side⟧、⟦Four screens⟧或⟦Presenter with camera⟧。',
      '<b>会议。</b>⟦Start meeting⟧和⟦End meeting⟧，会议室摄像机的开关，以及字幕（需会议 AI）。',
      '<b>会议室屏幕。</b>屏幕的实时画面。把信号源拖到窗口上，或从电脑拖入图片或视频。',
      '<b>今天的会议。</b>来自会议室日历的当前会议和之后的会议。'] }],
    steps: [
      ['允许演示者投屏', '如果设置了由主持人允许每位演示者，等待中的访客会以琥珀色显示，并带有<b>⟦Let in⟧</b>和<b>⟦Decline⟧</b>。'],
      ['切换布局', '按一个布局按钮。<b>⟦Automatic⟧</b>在一人投屏时全屏显示，两人或以上时并排显示。'],
      ['结束会议', '按<b>⟦End meeting⟧</b>。所有投屏停止，摄像机关闭，投屏码更换，欢迎屏幕重新出现。']],
    tips: [['🧹', '⟦End meeting⟧就是会议室的“复位”按钮。连接日历后，会议室还能在最后一场会议结束时自动复位（见 <a href="#calendar">日历</a>）。']] },
  { id: 'room-settings', title: '会议室和投屏设置', minutes: 4,
    lead: '会议室名称、欢迎屏幕、摄像机、笔记本线缆，以及访客投屏的方式：浏览器、AirPlay、Miracast 和线缆。',
    shots: [{ img: 'room-settings', cap: 'Boardroom 的⟦Room & sharing⟧。', pins: [
      '<b>⟦Room name⟧。</b>显示在欢迎屏幕、触摸面板和投屏页面上，iPhone 搜索屏幕时也会看到。',
      '<b>欢迎语和访客 Wi-Fi。</b>会议室名称下方的一行文字，以及访客投屏时连接的 Wi-Fi。',
      '<b>会议室摄像机。</b>“⟦Presenter with camera⟧”使用的摄像机，也会借给笔记本使用（见 <a href="#byom">自带会议</a>）。',
      '<b>笔记本线缆。</b>会议桌线缆的 HDMI 输入。笔记本一插上，画面就会出现。',
      '<b>自动和主持人批准。</b>有人开始或停止投屏时屏幕自动切换；也可以让主持人先批准每位演示者。',
      '<b>开关屏幕。</b>有人演示时打开屏幕，⟦End meeting⟧时关闭（需在显示屏页面设置屏幕电源）。',
      '<b>AirPlay。</b>iPhone、iPad 和 Mac 用“屏幕镜像”投屏，无需应用。可选：每场会议中每台设备第一次镜像时要求输入投屏码。',
      '<b>Miracast。</b>Android 手机和 Windows 笔记本无需应用即可投屏。需要会议室电脑有 Wi-Fi 网卡并启用 Windows 的“无线显示器”功能。',
      '<b>在触摸屏上书写。</b>会议室的触摸屏可在画面上书写：批注和白板。',
      '<b>空闲关闭。</b>屏幕在若干分钟无内容后关闭（0 = 从不）。'] }],
    more: `<h3>投屏方式</h3><table class="t"><tr><th>方式</th><th>适用于</th><th>操作</th></tr>
      <tr><td><b>浏览器</b></td><td>任何笔记本（Windows、Mac、Linux、Chromebook）</td><td>打开欢迎屏幕上的地址，输入投屏码，按⟦Share my screen⟧</td></tr>
      <tr><td><b>Hipersign Share 应用</b></td><td>Android 手机和平板</td><td>扫描欢迎屏幕上的二维码</td></tr>
      <tr><td><b>AirPlay</b></td><td>iPhone、iPad、Mac</td><td>屏幕镜像 → 会议室名称</td></tr>
      <tr><td><b>Miracast</b></td><td>Android、Windows</td><td>投射 / Smart View，或 Windows + K</td></tr>
      <tr><td><b>线缆</b></td><td>任何有 HDMI 的设备</td><td>插上即可</td></tr></table>
      <p>投屏页面使用 HTTPS。第一次打开时，浏览器会提示会议室电脑的证书是它自己签发的：选择<b>高级</b>，再选择<b>继续</b>。安装会议室电脑的证书（步骤见 <code>/trust</code>）后，这个提示就不再出现。</p>`,
    tips: [['📶', '访客必须在能访问会议室电脑的网络上：通常是访客 Wi-Fi，前提是 IT 部门允许它访问会议室电脑。']] },
  { id: 'share', title: '投屏到会议室屏幕', minutes: 3,
    lead: '访客要做的事，无需安装任何东西：打开地址、输入投屏码、投屏。可以把这一页发给访客和新员工。',
    shots: [{ img: 'share', cap: '访客笔记本上的投屏页面。', pins: [
      '<b>⟦Room code⟧。</b>显示在会议室屏幕和触摸面板上的投屏码。每场会议结束时更换。',
      '<b>⟦Your name⟧。</b>显示给主持人并显示在会议室屏幕上，让大家知道谁在投屏。',
      '<b>⟦Share my screen⟧。</b>浏览器会询问要分享什么：整个屏幕、一个窗口，或一个浏览器标签页（标签页还可以分享声音）。',
      '<b>⟦Camera⟧、⟦Photos or videos⟧、⟦PDF document⟧。</b>从手机分享：手机摄像头、手机里的照片和视频，或逐页显示的 PDF。'] }],
    steps: [
      ['打开地址', '输入欢迎屏幕上显示的地址（例如 <code>https://10.20.6.10:8443/share</code>），或用手机扫描二维码。'],
      ['输入投屏码和姓名', '4 位投屏码显示在会议室屏幕和触摸面板上。'],
      ['投屏', '按<b>⟦Share my screen⟧</b>并选择要分享的内容。投屏时可以在会议室屏幕上书写，<b>⟦Stop sharing⟧</b>结束投屏。']],
    tips: [['🔊', '要分享视频的声音，请分享浏览器<b>标签页</b>，并勾选“同时分享标签页音频”。'],
      ['📱', '在 iPhone 和 iPad 上使用<b>屏幕镜像</b>；在 Android 手机上，免费的 <b>Hipersign Share</b> 应用可分享整个屏幕。']] },
  { id: 'room-control', title: '会议室控制页面和触摸面板', minutes: 4,
    lead: '参会者用会议桌上的平板，也就是触摸面板，来控制会议室。会议室控制页面供用笔记本的主持人使用，功能相同。',
    shots: [{ img: 'panel', cap: 'Boardroom 会议桌上的触摸面板。', pins: [
      '<b>菜单。</b>主页、布局、书写、摄像机、会议室（灯光、窗帘、空调）和声音。',
      '<b>⟦Share to this room⟧。</b>投屏码、手机用的地址和二维码，以及笔记本线缆。',
      '<b>⟦Room booking⟧。</b>当前或下一场会议：签到、延长 15 或 30 分钟，或在空闲时立即预订会议室。',
      '<b>会议按钮。</b>开始会议、摄像机、字幕、开关屏幕、静音和⟦End meeting⟧。',
      '<b>⟦Quick controls⟧。</b>在控制台中设置的会议室控制按钮，例如灯光和窗帘。',
      '<b>设置。</b>面板本身的设置，受控制台中设置的 PIN 保护。'] },
      { img: 'room-control', cap: '会议室控制页面（/room），供用笔记本的主持人使用。', pins: [
      '<b>投屏码和⟦New code⟧。</b>投屏码；⟦New code⟧生成另一个。',
      '<b>⟦Screen layout⟧。</b>投屏如何铺满屏幕。',
      '<b>⟦Presenters⟧。</b>谁在屏幕上，包括笔记本线缆。<b>⟦Stop⟧</b>移除其中一个。',
      '<b>⟦Sound⟧。</b>会议室音量和⟦Mute⟧。',
      '<b>⟦End meeting⟧。</b>停止所有投屏，显示欢迎屏幕并更换投屏码。'] }],
    tips: [['🔐', '为面板设置<b>设置 PIN</b>（⟦Touch panels & controls⟧），这样会议中任何人都无法更改面板的设置。']] },
  { id: 'draw', title: '书写和白板', minutes: 3,
    lead: '在会议室屏幕的画面上书写，或打开一块干净的白板，可以用笔记本、手机、触摸面板或会议室触摸屏。书写内容可保存为图片或 PDF。',
    shots: [{ img: 'draw', cap: '主持人从概览页打开的屏幕书写。', pins: [
      '<b>页面。</b>前后翻页；+ 添加一页。',
      '<b>⟦Whiteboard⟧。</b>用一张干净的白纸代替画面。',
      '<b>⟦Only host⟧。</b>只有主持人可以书写，访客观看。',
      '<b>⟦Save⟧。</b>本页保存为图片，或全部页面保存为 PDF；二维码可把文件带到手机上。',
      '<b>工具。</b>笔、荧光笔、直线、箭头、矩形、圆形、文字和橡皮擦。',
      '<b>颜色和粗细。</b>笔的颜色和线条粗细。',
      '<b>撤销和清除。</b>撤销上一笔，或清空本页。'] }],
    steps: [
      ['开始书写', '在概览页按<b>⟦Draw / whiteboard⟧</b>。访客在投屏页面按<b>⟦Draw on the room screen⟧</b>，或打开 <code>/draw</code> 并输入投屏码。'],
      ['保存', '在会议结束前按<b>⟦Save⟧</b>：⟦End meeting⟧会清除书写内容。']],
    tips: [['✍️', '开启“⟦The room's touch screen draws on the picture (annotation and whiteboard)⟧”（⟦Room & sharing⟧）后，大家可以直接用手指在屏幕上书写。']] },
  { id: 'byom', title: '自带会议', minutes: 3,
    lead: '在 Teams、Zoom、Meet 或 Webex 通话中的笔记本可以使用会议室的摄像机、麦克风和扬声器，通话画面显示在会议室屏幕上。会议室中无需安装任何东西。',
    shots: [{ img: 'byom', cap: '⟦Bring your own meeting⟧。', pins: [
      '<b>把会议室借给笔记本。</b>开启此功能。笔记本打开 Room Connect 页面（或 Hipersign Room Connect 应用）并输入会议室码。',
      '<b>摄像机、麦克风、扬声器。</b>笔记本可以使用会议室的哪些设备。',
      '<b>⟦Save⟧。</b>保存选择。'] },
      { img: 'connect', cap: '笔记本上的 Room Connect：姓名、会议室码、连接。', pins: ['<b>⟦Your name⟧。</b>显示在会议室中。', '<b>⟦Room code⟧。</b>与投屏码相同。', '<b>⟦Connect⟧。</b>笔记本获得会议室摄像机和麦克风；在通话中选择“Hipersign Room Camera”。'] }],
    steps: [
      ['在笔记本上', '打开 <code>https://&lt;会议室电脑&gt;:8443/connect</code>（或 Room Connect 应用），输入姓名和会议室码，按<b>⟦Connect⟧</b>。'],
      ['在通话中', '摄像机选择 <b>Hipersign Room Camera</b>，并选择会议室麦克风；像平常一样把屏幕分享到会议室。']],
    tips: [['📷', '同时作为会议室屏幕信号源的摄像机可能会被占用。会议室摄像机同一时间只在一个地方使用。']] },
  { id: 'calendar', title: '日历和会议室预订', minutes: 4,
    lead: '连接会议室日历后，欢迎屏幕、触摸面板和控制台都会显示会议。大家可以在面板上预订和签到，会议室会自动做好准备并自动复位。',
    shots: [{ img: 'calendar', cap: '使用 Wall Pro 日历、正在进行预订会议的 Boardroom。', pins: [
      '<b>当前和下一场。</b>正在使用的日历、当前会议、下一场会议以及今天的会议数。',
      '<b>日历。</b>Microsoft 365、Google Workspace、已发布的日历链接（只读），或 Wall Pro 自带的日历。',
      '<b>标题和预订。</b>显示会议标题（私人会议只显示组织者），并允许在面板上预订。',
      '<b>会前准备，会后复位。</b>每场会议前 2 分钟打开屏幕和欢迎屏幕；最后一场会议结束时停止投屏、更换投屏码并关闭屏幕。',
      '<b>释放未使用的会议室。</b>如果在这段时间内无人签到（在面板上或通过投屏），预订将被释放。',
      '<b>今天。</b>当天的会议。',
      '<b>延长或结束。</b>当前会议延长 15 分钟，或提前结束。'] }],
    more: `<h3>连接日历</h3><table class="t"><tr><th>日历</th><th>所需条件</th></tr>
      <tr><td><b>Microsoft 365 / Exchange Online</b></td><td>具有 Calendars.ReadWrite 权限的应用注册、它的客户端密码，以及会议室邮箱。</td></tr>
      <tr><td><b>Google Workspace</b></td><td>服务帐号密钥和会议室日历的 ID。</td></tr>
      <tr><td><b>已发布的链接（ICS）</b></td><td>日历的 ICS 地址。只显示会议；预订和签到需要使用其他方式之一。</td></tr>
      <tr><td><b>Wall Pro 日历</b></td><td>无需任何条件：预订保存在会议室电脑上，可在面板和这里预订。</td></tr></table>`,
    tips: [['🔍', '更改连接后按<b>⟦Check the calendar⟧</b>：会显示今天的会议，或日历服务返回的错误。']] },
  { id: 'panels', title: '触摸面板和会议室控制', minutes: 4,
    lead: '配对会议室中的平板，用 PIN 保护它们的设置，并为灯光、窗帘、投影幕和空调创建按钮。',
    shots: [{ img: 'panels', cap: 'Boardroom 的⟦Touch panels & controls⟧。', pins: [
      '<b>面板、在线、按钮、PIN。</b>已配对和在线的面板数、按钮数，以及是否设置了设置 PIN。',
      '<b>⟦Touch panels⟧。</b>每块已配对的面板、它的地址和最后在线时间。⟦Edit⟧可重命名或改为门牌；⟦Remove⟧取消配对。',
      '<b>⟦Pair a panel⟧。</b>输入平板在 <code>/panel</code> 显示的六位数字。',
      '<b>设置 PIN。</b>4 到 8 位数字，保护面板的设置。',
      '<b>⟦Room controls⟧。</b>面板上的按钮：分组、名称和每个按钮发送的内容。拖动可调整顺序；<b>⟦Press⟧</b>可试按一个。',
      '<b>⟦Add button⟧。</b>新按钮。'] },
      { img: 'panel-button', cap: '一个会议室控制按钮。', pins: [
      '<b>分组和名称。</b>灯光、窗帘、显示屏、空调或其他，以及按钮上的文字。',
      '<b>发送内容。</b>网络命令（TCP 或 UDP）、串口命令（RS232）、网址（HTTP）、网络唤醒，或 Wall Pro 命令。',
      '<b>地址。</b>发送到哪里，以及要发送的文字。一个按钮可以发送多个步骤，步骤之间可以等待。',
      '<b>⟦Test⟧。</b>立即发送。',
      '<b>⟦Save⟧。</b>保存按钮。'] }],
    tips: [['🧩', '大多数灯光、窗帘和空调控制器都接受网址或网络命令，其说明书中会列出。']] },
  { id: 'idle', title: '空闲屏幕', minutes: 3,
    lead: '无人使用会议室时，屏幕可以播放您自己的图片、视频、网页和消息，一有人投屏或会议开始就立即停止。',
    shots: [{ img: 'idle', cap: 'Boardroom 的空闲屏幕。', pins: [
      '<b>当前播放。</b>空闲屏幕是否在播放，以及没有播放的原因（会议室正在使用、不在播放时段）。',
      '<b>⟦Play the idle screen⟧。</b>开启后，在空闲若干分钟后播放。',
      '<b>时间。</b>开始和结束时间，以及星期。',
      '<b>角落的投屏卡片。</b>在角落保留一张显示投屏码和二维码的小卡片。',
      '<b>幻灯片。</b>按顺序排列的幻灯片，每张都有自己的时长。拖动可调整顺序。',
      '<b>添加幻灯片。</b>图片或视频、网页、文字，或投屏画面。',
      '<b>⟦Preview⟧和⟦Save⟧。</b>⟦Preview⟧按实际效果打开会议室屏幕的页面；⟦Save⟧保存幻灯片。'] },
      { img: 'idle-screen', cap: '空闲屏幕正在播放一张文字幻灯片，角落有投屏卡片。', pins: [] }],
    tips: [['🎞', '视频须为 MP4（H.264）或 WebM；图片为 PNG、JPG 或 GIF。请先在<b>⟦Sources⟧</b>页面上传。']] }
]},
{ group: '屏幕', icon: '🖥', topics: [
  { id: 'screen-control', title: '屏幕控制', minutes: 4,
    lead: '屏幕控制用于安排投屏以外会议室屏幕显示的内容：会议室摄像机、电脑、网页和文件。<b>⟦Live⟧</b>开启时，每个更改都会立即显示到屏幕上。',
    shots: [{ img: 'screen-control', cap: '两块屏幕上显示“Board meeting”布局的屏幕控制。', pins: [
      '<b>信号源。</b>所有可以上屏的内容。拖一个到屏幕上，或按 <b>+</b>。',
      '<b>布局标签。</b>每个已保存的布局一个标签。点击标签即可把该布局放到屏幕上。',
      '<b>工具。</b>撤销和重做、吸附、⟦Message…⟧、⟦Quick layouts⟧、⟦Grid…⟧、⟦Clear wall⟧和⟦Save as…⟧。',
      '<b>⟦Live⟧。</b>开启：每个更改立即上屏。关闭：先准备好，再按<b>⟦Take to wall⟧</b>。',
      '<b>会议室屏幕。</b>实时画面；每个矩形是一个窗口。拖动窗口可移动，拖动角落可调整大小。',
      '<b>布局设置。</b>布局的名称、背景和窗口；点击一个窗口可打开它自己的设置。'] }],
    tips: [['🧭', '屏幕控制与 Wall Pro 的墙面控制是同一页面。其中的<a href="/guide/?p=wall#windows" target="_blank">窗口章节</a>解释了每一项设置。']] },
  { id: 'sources', title: '信号源', minutes: 3,
    lead: '信号源是会议室屏幕可以显示的任何内容：会议室摄像机、笔记本线缆、电脑、网页、视频、图片或 PDF。每个只需添加一次。',
    shots: [{ img: 'sources', cap: 'Boardroom 的信号源。', pins: [
      '<b>添加信号源。</b>上传视频、图片或 PDF，在网络上查找摄像机，或手动添加视频流、电脑（VNC 或 RDP）、网页或输入。',
      '<b>筛选。</b>全部、正在上屏、需要关注（无信号）或未使用。',
      '<b>搜索和文件夹。</b>按名称、地址或文件夹查找。',
      '<b>一个信号源。</b>它的画面、类型、地址、格式和状态；使用、编辑和删除。'] }],
    tips: [['📎', '访客的投屏不是信号源：有人投屏时会自动出现。']] },
  { id: 'layouts', title: '布局和计划', minutes: 3,
    lead: '布局是已保存的屏幕排列，可以从控制台、触摸面板或计划一键调用。',
    shots: [{ img: 'layouts', cap: 'Boardroom 的布局。', pins: [
      '<b>⟦New layout⟧。</b>从空屏幕或当前屏幕内容的副本开始新建布局。',
      '<b>文件夹和筛选。</b>某个文件夹、收藏、已计划或已锁定的布局。',
      '<b>一个布局。</b>窗口的小示意图和说明。<b>⟦On the wall⟧</b>标出当前在屏幕上的布局。',
      '<b>⟦Recall to wall⟧。</b>把布局放到屏幕上。'] }],
    steps: [
      ['按时间切换屏幕', '在页面下方的计划中，选择一个布局或<b>⟦Turn screens off⟧</b>、星期和时间，然后按<b>⟦Add schedule⟧</b>。'],
      ['现成的布局', '每台会议室电脑都有<b>⟦Meeting room⟧</b>（欢迎屏幕和投屏）、<b>⟦Test pattern⟧</b>和<b>⟦Display numbers⟧</b>。']],
    tips: [['🔒', '锁定大家依赖的布局（⋯ → 锁定）。只有管理员可以更改已锁定的布局。']] },
  { id: 'displays', title: '显示屏和屏幕电源', minutes: 4,
    lead: '会议室有几块屏幕、如何排列，以及开关屏幕的控制方式。',
    shots: [{ img: 'displays', cap: 'Boardroom 两块屏幕的⟦Displays & screen power⟧。', pins: [
      '<b>屏幕及其尺寸。</b>名称、横向和纵向的屏幕数，以及每块屏幕的分辨率。',
      '<b>输出。</b>会议室电脑的哪个输出接哪块屏幕。',
      '<b>应用。</b>保存排列。',
      '<b>⟦Screen power⟧。</b>屏幕电源控制：Samsung MDC、LG、PJLink（投影仪和许多显示屏）或网络唤醒，通过网络或 RS232。'] }],
    steps: [['检查线缆', '调用<b>⟦Display numbers⟧</b>布局：每块屏幕显示自己的编号，两根线缆接反了一眼就能看出。']],
    tips: [['💤', '设置好屏幕电源后，有人演示时会议室会打开屏幕，在⟦End meeting⟧时或空闲若干分钟后关闭（⟦Room & sharing⟧）。']] },
  { id: 'audio', title: '声音', minutes: 2,
    lead: '会议室的音量、声音输出到哪里，以及哪些窗口可以播放声音。',
    shots: [{ img: 'audio', cap: '⟦Audio⟧。', pins: [
      '<b>会议室输出。</b>音量、⟦Mute⟧和声音输出（屏幕扬声器、条形音箱或功放）。',
      '<b>窗口的声音。</b>播放哪个信号源的声音。演示者分享声音时，投屏会播放自己的声音。'] }],
    tips: [['🔈', '大家在触摸面板上调节音量；这个页面设置声音输出到哪里。']] }
]},
{ group: 'AI 和录制', icon: '✨', topics: [
  { id: 'ai', title: '会议室私有 AI', minutes: 5,
    lead: '屏幕上的实时字幕、包含决定和待办事项的会议纪要、语音命令、人数统计和摄像机取景，全部在会议室电脑上计算完成。声音和文字从不离开这台电脑。',
    shots: [{ img: 'ai', cap: '会议 AI 设置。', pins: [
      '<b>开启。</b>在这台电脑上启动会议 AI。试用期内可以试用；之后需要按年订购的 AI 附加组件。',
      '<b>模型。</b>用于字幕的语音模型和用于纪要的文本模型；模型越大效果越好，需要的内存也越多。',
      '<b>保留时间。</b>转录和纪要保留的天数；有显卡时会使用显卡。',
      '<b>⟦Live captions⟧。</b>会议中的字幕、所讲语言、麦克风，以及字幕显示的位置和大小。',
      '<b>⟦Smart room⟧。</b>用会议室摄像机统计人数、有人进入时打开屏幕、释放未使用的预订、语音命令、自动取景和跟随演示者。'] }],
    more: `<h3>语音命令</h3><p>说出唤醒词（例如“Wall Pro”），然后说：开始会议、结束会议、打开字幕、关闭字幕、打开摄像机、关闭摄像机、打开屏幕、关闭屏幕、一个大屏、并排、显示四个、自动布局。</p>
      <h3>语言</h3><p>字幕和纪要支持英语、印地语、阿拉伯语、中文（普通话和粤语）、西班牙语、德语、意大利语和法语，也可以自动检测语言。</p>`,
    tips: [['🖥', 'AI 需要性能强的会议室电脑：至少 16 GB 内存，建议 32 GB 或配备显卡。如果这台电脑配置不够，页面会提示。']] },
  { id: 'recordings', title: '录制', minutes: 2,
    lead: '把会议室屏幕显示的内容录制为会议室电脑上的视频文件，例如一次培训。',
    shots: [{ img: 'recordings', cap: '⟦Recordings⟧。', pins: [
      '<b>录制…。</b>录制什么、名称、何时停止以及画质。',
      '<b>正在录制、已保存、空间。</b>正在进行的录制、已保存的录制和剩余磁盘空间。',
      '<b>录制列表。</b>播放、下载或删除每个录制。',
      '<b>位置和方式。</b>文件夹、画质和帧率，以及何时删除旧录制。'] }],
    tips: [['⚖️', '录制会议时请告知参会者。须遵守贵公司关于录制的规定。']] }
]},
{ group: '设置', icon: '⚙️', topics: [
  { id: 'users', title: '用户和访问权限', minutes: 3,
    lead: '为每位维护会议室的人创建自己的帐户。只投屏的访客不需要帐户。',
    shots: [{ img: 'users', cap: '⟦Users & access⟧。', pins: [
      '<b>⟦Add user⟧。</b>新帐户及其初始密码。',
      '<b>帐户。</b>角色、访问权限、最后登录时间和状态。<b>⟦Edit⟧</b>修改用户；帐户可以停用而不删除。',
      '<b>登录。</b>所有人使用两步登录，或使用 Active Directory 登录。',
      '<b>安全。</b>其他电脑只能使用 HTTPS、空闲时自动退出、密码规则，以及多次输错密码后锁定。'] }],
    tips: [['🏢', '<b>单点登录</b>让大家可以用 Microsoft 365、Google Workspace 或其他公司帐户登录。']] },
  { id: 'licence', title: '许可证和功能', minutes: 2,
    lead: '这台会议室电脑的许可证包含什么，直接从许可证中读取。',
    shots: [{ img: 'licence', cap: '⟦Licence & features⟧。', pins: [
      '<b>客户和机器 ID。</b>机器 ID 标识这台电脑；Hipersign 根据它制作许可证。',
      '<b>Meet Pro。</b>版本（Standard 或 Plus），以及包含的每项功能，其中包括无线投屏。',
      '<b>⟦Print / PDF⟧。</b>可发送给供应商的页面。'] }],
    steps: [['激活许可证', '在<b>⟦System⟧</b> → 许可证中按<b>⟦Activate online⟧</b>。没有互联网时，按<b>⟦No internet?⟧</b>并把机器 ID 发送给 Hipersign，然后按<b>⟦Add licence key⟧</b>。']],
    tips: [['⏳', '新的会议室电脑有 30 天包含全部功能的试用期。无线投屏试用期结束后，在获得许可证之前访客将无法投屏；屏幕、线缆和面板仍可正常使用。']] },
  { id: 'eventlog', title: '事件日志', minutes: 2,
    lead: '人员、触摸面板、计划以及会议室电脑本身的每项更改都会写入事件日志，并记录是谁在何时做的。',
    shots: [{ img: 'eventlog', cap: '⟦Event log⟧。', pins: ['<b>⟦Download CSV⟧。</b>以电子表格文件下载日志。', '<b>类别。</b>只显示会议室、布局、信号源、用户等。', '<b>事件。</b>时间、操作人、类别、发生了什么以及结果。'] }],
    tips: [['🔎', '谁结束了会议、谁投了屏、哪块面板预订了会议室：选择会议室类别。']] },
  { id: 'system', title: '系统、更新和备份', minutes: 3,
    lead: '系统页面显示会议室电脑的运行状况，并包含其设置：更新、许可证、时钟、控制系统、备份和警报。',
    shots: [{ img: 'system', cap: '系统页面顶部。', pins: [
      '<b>会议室屏幕引擎。</b>绘制会议室屏幕的程序：状态、显卡和帧率。屏幕停止时可重启它。',
      '<b>运行状况。</b>处理器、内存、显卡、磁盘和运行时间。',
      '<b>更新。</b>已安装的版本；上传更新包。',
      '<b>语言和许可证。</b>会议室电脑的语言，以及许可证状态和机器 ID。'] }],
    tips: [['💾', '会议室设置完成后下载一份备份（在页面下方），并保存在会议室电脑以外的地方。']] },
  { id: 'api', title: 'API 和控制系统', minutes: 2,
    lead: 'Crestron、AMX、Extron、Q-SYS 或您自己的软件都可以控制会议室：相同的命令可在控制台、Telnet、RS232 和 HTTP 中使用。',
    shots: [{ img: 'api', cap: '⟦API & control⟧。', pins: ['<b>命令控制台。</b>输入命令（试试 <code>HELP</code>）并按运行。', '<b>现成命令。</b>每条都可以在这里运行，或复制为 HTTP 调用。', '<b>开发者工具包。</b>API 参考和客户端。'] }],
    more: `<h3>会议室命令</h3><table class="t"><tr><th>命令</th><th>作用</th></tr>
      <tr><td><code>ROOM END</code></td><td>结束会议（并生成新投屏码）</td></tr><tr><td><code>ROOM CODE</code>、<code>ROOM STATUS</code></td><td>投屏码；谁在投屏、谁在等待</td></tr>
      <tr><td><code>ROOM LAYOUT side</code></td><td>屏幕布局：auto、full、side、quad 或 camera</td></tr><tr><td><code>ROOM APPROVE ALL</code>、<code>ROOM STOP 1</code></td><td>允许等待中的演示者；停止屏幕 1 上的投屏</td></tr>
      <tr><td><code>LAYOUT RECALL "Board meeting"</code></td><td>把布局放到屏幕上</td></tr><tr><td><code>AUDIO VOLUME 60</code>、<code>AUDIO MUTE</code></td><td>音量和静音</td></tr>
      <tr><td><code>STATUS?</code></td><td>会议室电脑的状态</td></tr></table><p>在命令控制台输入 <code>HELP</code> 可查看您所用版本的完整命令列表。</p>`,
    tips: [['🔑', 'API 密钥在<b>⟦System⟧</b> → 控制系统中。']] }
]},
{ group: '帮助', icon: '🛟', topics: [
  { id: 'troubleshooting', title: '故障排除', minutes: 4,
    lead: '常见问题，以及首先要检查的地方。',
    faq: [
      ['访客打不开投屏页面', '访客必须在能访问会议室电脑的网络上（访客 Wi-Fi 往往是隔离的：请询问 IT）。地址以 <b>https://</b> 开头，端口为 8443。第一次打开时浏览器会提示证书问题：选择高级，再选择继续。'],
      ['投屏码被拒绝', '每次⟦End meeting⟧和⟦New code⟧都会更换投屏码。请重新查看会议室屏幕或触摸面板上的投屏码。'],
      ['投屏画面黑屏或卡顿', '分享带视频的整个屏幕很占资源；改为分享窗口或浏览器标签页。Wi-Fi 慢会让画面卡顿：试试线缆。'],
      ['分享的视频没有声音', '分享浏览器<b>标签页</b>并勾选“同时分享标签页音频”。检查会议室是否静音（触摸面板或⟦Audio⟧）。'],
      ['iPhone 找不到会议室', '必须开启 AirPlay（⟦Room & sharing⟧），且 iPhone 与会议室电脑在同一网络。'],
      ['触摸面板显示正在重新连接', '平板断网或会议室电脑重启了。它会自动重新连接；如果没有，请刷新页面。'],
      ['日历中的会议没有显示', '在<b>⟦Calendar⟧</b>页面按<b>⟦Check the calendar⟧</b>：会显示 Microsoft 365 或 Google 返回的错误。'],
      ['屏幕一直不亮', '检查显示屏页面上的⟦Screen power⟧，以及屏幕自身菜单中是否开启了网络控制。'],
      ['技术支持要求诊断文件', '在<b>⟦System⟧</b> → 诊断和维护中按<b>⟦Download the diagnose file⟧</b>。文件中不含密码。']] },
  { id: 'glossary', title: 'Meet Pro 常用词', minutes: 2,
    lead: '本指南和控制台使用的词语，集中在一处。',
    glossary: [
      ['会议室电脑', '连接会议室屏幕、摄像机和扬声器并运行 Meet Pro 的电脑。'],
      ['控制台', '在任何电脑上设置和维护会议室的网页。'],
      ['投屏码', '访客投屏时输入的 4 位数字；每场会议后更换。'],
      ['演示者', '正在把自己的屏幕分享到会议室的人。'],
      ['欢迎屏幕', '无人投屏时会议室屏幕显示的内容：会议室名称、下一场会议和投屏方法。'],
      ['空闲屏幕', '会议室未使用时播放的您自己的幻灯片。'],
      ['触摸面板', '会议室内用于主持会议的平板。'],
      ['门牌', '会议室外显示预订情况的平板（Book Pro）。'],
      ['会议室控制按钮', '触摸面板上向灯光、窗帘或其他设备发送命令的按钮。'],
      ['Room Connect', '把会议室的摄像机、麦克风和扬声器借给通话中的笔记本。'],
      ['AirPlay / Miracast', 'Apple 设备 / Android 和 Windows 自带的屏幕镜像。'],
      ['签到', '在面板上或通过投屏确认已预订的会议已经开始。'],
      ['布局', '已保存的会议室屏幕排列。'],
      ['信号源', '会议室屏幕可以显示的任何内容：摄像机、线缆、电脑、网页、文件。'],
      ['机器 ID', '为许可证标识会议室电脑的代码。']] }
]}
];
