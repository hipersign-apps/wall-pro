// Hipersign Wall Pro 用户指南：简体中文文本。方括号中的英文 = 控制台上按钮的名称，由 tools/guide/make-content.py 根据 console/i18n/zh.json 填入。
window.GUIDE = [
{ group: '入门', icon: '🚀', topics: [
  { id: 'welcome', title: '欢迎使用 Wall Pro', minutes: 2, flow: true,
    lead: 'Wall Pro 通过网页浏览器运行您的视频墙：摄像机、电脑、采集输入、网页和文件，显示在任意数量的显示屏上，按您想要的方式排列，一键切换。',
    body: `<p><b>控制器</b>（Hipersign V-Server 或其他运行 Wall Pro 的电脑）连接着视频墙的各块显示屏。它解码每一路摄像机和输入，在所有显示屏上绘制一幅完整的大画面。您通过<b>控制台</b>（一个网页）来操作，自己的电脑上无需安装任何软件。</p>
      <p>您只需使用五个基本模块。第一天用前三个就够了：添加信号源，把它们拖到墙上，把排列保存为布局。</p>`,
    tips: [['💡', '第一次使用？从<a href="#quickstart">10 分钟上墙</a>开始，它会按顺序带您完整走一遍。'],
      ['🧪', '还没有连接视频墙？管理员可以从账户菜单打开<b>模拟器</b>：它在浏览器标签页中绘制一面虚拟墙，带有演示摄像机和电脑，您可以用它练习本指南中的所有操作。']] },
  { id: 'quickstart', title: '10 分钟上墙', minutes: 10, quick: true,
    lead: '从一台新控制器到墙上的一个已保存布局，只需五步。每完成一步就勾选一步。',
    steps: [
      ['登录', '在 Chrome 或 Edge 中打开控制器的地址并登录，第一次登录时设置您自己的密码。', 'signin', '#signin'],
      ['添加摄像机和电脑', '打开 <b>⟦Sources⟧</b> → <b>⟦Find cameras⟧</b> 从网络中添加摄像机，或用 <b>⟦Add source⟧</b> 添加视频流、电脑、网页或文件。采集输入会自动出现。', 'sources', '#sources'],
      ['把它们放到墙上', '打开 <b>⟦Wall control⟧</b>，把信号源从列表拖到墙上，或按信号源旁边的 <b>+</b>。用 <b>⟦Quick layouts⟧</b> 一键排列。', 'wall', '#place'],
      ['保存布局', '按 <b>⟦Save as…⟧</b>，为排列起一个名字，例如“白班”，然后按 <b>⟦Save⟧</b>。它会成为墙上方的一个标签。', 'save-as', '#layouts'],
      ['随时调用', '点击布局的标签，或在 <b>⟦Layouts & schedules⟧</b> 页面按 <b>⟦Recall to wall⟧</b>。墙面一步切换，并带有短暂的淡入淡出。', 'layouts', '#layouts']],
    tips: [['🎉', '这就是完整的基本流程。计划、告警、录像和路由都建立在信号源和布局之上。']] },
  { id: 'console', title: '控制台一览', minutes: 3,
    lead: '控制台是您运行视频墙的网页。每个页面的顶栏和菜单都相同，学一次就够了。',
    shots: [{ img: 'console', cap: '打开了墙面控制页面的控制台，操作员大部分时间都在这里。', pins: [
      '<b>产品切换器。</b>显示您所在的 Hipersign 产品（Wall Pro）。如果控制器还运行 Meet Pro、Book Pro 或 Sign Pro，可在这里切换。旁边是版本号。',
      '<b>状态。</b>墙面引擎的帧率、有信号的采集输入数量，以及引擎绘制墙面的方式。绿色表示正常，琥珀色需要查看。告警、墙上的消息和正在进行的录像也显示在这里。',
      '<b>⟦? Help⟧。</b>用自己的话提问，或打开本指南。',
      '<b>搜索。</b>输入文字即可找到任何页面、按钮、信号源或布局。快捷键：<kbd>Ctrl</kbd> + <kbd>K</kbd>。',
      '<b>语言。</b>English、العربية（阿拉伯语）或简体中文。每个人可以选择自己的语言。',
      '<b>您的账户。</b>您的姓名和角色。可打开 ⟦Customise menu⟧、模拟器（管理员）、⟦Classic look⟧、⟦Change password⟧ 和 ⟦Sign out⟧。',
      '<b>主菜单。</b>上方是 Wall Pro 的页面，下方是设置。您只能看到您的角色允许的页面。'] }],
    tips: [['💡', '更喜欢旧版外观？打开账户菜单，选择 <b>⟦Classic look⟧</b>。两种外观的功能完全相同。'],
      ['🧭', '菜单可以折叠为只显示图标，<b>⟦Customise menu⟧</b>（菜单底部）可以隐藏您从不使用的页面。隐藏的页面对其他人仍然可用。']] },
  { id: 'signin', title: '登录、密码和角色', minutes: 3,
    lead: '每个人都用自己的用户名登录，因此事件日志会显示谁做了什么。您能更改哪些内容取决于您的角色。',
    shots: [{ img: 'signin', cap: '登录页面。', pins: ['<b>用户名。</b>管理员给您的用户名。', '<b>密码。</b>您的密码。第一次登录时需设置自己的密码（见下文）。', '<b>⟦Sign in⟧。</b>打开控制台。', '<b>⟦Forgot password?⟧</b> 向您账户的电子邮箱发送一个设置新密码的链接。账户没有邮箱？由管理员为您设置新密码。'] }],
    steps: [
      ['打开地址', '在控制器本机上打开 <code>http://localhost:8080</code>。在网络中的其他电脑上打开 <code>http://&lt;控制器名称或地址&gt;:8080</code>。推荐使用 Chrome 和 Edge。'],
      ['登录', '输入用户名和密码，按 <b>⟦Sign in⟧</b>。新控制器的初始用户为 <b>admin</b>，密码为 <b>admin</b>。'],
      ['设置您自己的密码', '第一次登录时，Wall Pro 会要求设置新密码（至少 8 个字符，除非管理员要求更长）。修改密码之前无法继续。', 'first-password'],
      ['两步登录（如已开启）', '如果管理员开启了两步登录，页面还会要求输入身份验证器应用中的 6 位数字代码。']],
    more: `<h3>各角色能做什么</h3><table class="t"><tr><th>角色</th><th>可以</th></tr>
      <tr><td><b>⟦Operator⟧</b></td><td>调用布局，移动、替换窗口和调整窗口大小，显示消息，控制摄像机和电脑，开始录像。不能添加信号源或保存新布局。</td></tr>
      <tr><td><b>⟦Editor⟧</b></td><td>操作员能做的一切，并且可以添加信号源，创建布局、计划和告警，设置显示屏。</td></tr>
      <tr><td><b>⟦Administrator⟧</b></td><td>一切，包括用户和访问、许可证、系统设置、API 密钥和备份。</td></tr></table>
      <p>管理员还可以把某个人限制在部分墙面、信号源或布局，或取消其录像权限。如果本指南中的某个按钮在您的屏幕上没有出现，说明您的角色或权限不包含它。</p>`,
    tips: [['🔒', '随时可以从账户菜单（右上角）→ <b>⟦Change password⟧</b> 修改密码。']] }
]},
{ group: '墙面控制', icon: '🖥', topics: [
  { id: 'wall', title: '墙面控制页面', minutes: 4,
    lead: '在 ⟦Wall control⟧ 中决定墙上显示什么。只要 <b>⟦Live⟧</b> 开启，每项更改都会立即上墙，并且每项更改都可以撤销。',
    shots: [{ img: 'wall', cap: '演示场所的墙面控制：布局“Day shift”显示在由 8 块显示屏（横 4 竖 2）组成的墙上。', pins: [
      '<b>预览。</b>您在列表中点击的信号源的画面、地址和状态，以及 <b>⟦Add to wall⟧</b>（信号源支持时还有 <b>⟦Camera⟧</b> 或 <b>⟦Control⟧</b>）。▾ 可将其折叠，让列表更长。',
      '<b>查找信号源。</b>按名称搜索，或按类型：⟦Inputs⟧、⟦Cameras⟧、⟦PCs⟧、⟦Web⟧、⟦Media⟧、⟦Overlays⟧、⟦Sharing⟧、⟦Test⟧。★ 显示收藏，下方的列表选择文件夹。',
      '<b>信号源。</b>所有可以上墙的内容。把一个拖到墙上，或按 <b>+</b>。☆ 将其加入收藏。',
      '<b>布局标签。</b>每个已保存的布局一个标签。点击标签即可把该布局放到墙上；绿点标出当前在墙上的布局。<b>⟦+ New layout⟧</b> 在最后。',
      '<b>工具。</b>⟦Undo⟧ 和 ⟦Redo⟧、吸附、⟦Message…⟧、⟦Quick layouts⟧、⟦Grid…⟧、⟦Clear wall⟧ 和 ⟦Save as…⟧。',
      '<b>⟦Take control⟧。</b>为您保留这面墙，在您释放或移交之前，其他操作员无法更改它。',
      '<b>⟦Live⟧。</b>开启：每项更改立即上墙。关闭（⟦Preview⟧）：先准备好更改，再按 <b>⟦Take to wall⟧</b>。',
      '<b>墙面。</b>墙的实时画面。每个矩形是一个窗口，灰色数字是显示屏编号。',
      '<b>缩放。</b>− 和 + 放大墙面图（也可用 <kbd>Ctrl</kbd> + 鼠标滚轮），<b>⟦Fit⟧</b> 显示全部。<b>⟦Live beside⟧</b> 在您编辑其他布局时显示墙上当前的画面。',
      '<b>状态行。</b>墙上的布局、正在编辑的布局及其窗口数量，以及墙的尺寸。',
      '<b>布局设置。</b>布局的名称、描述和背景，以及从前到后的窗口。点击某个窗口可查看它自己的设置。'] }],
    tips: [['↩️', '操作有误？<kbd>Ctrl</kbd> + <kbd>Z</kbd>（或 <b>⟦Undo⟧</b>）可以逐步撤销每项更改，墙上也会随之恢复。'],
      ['🐢', '网络较慢时，取消勾选信号源搜索旁边的 <b>⟦Live⟧</b>：缩略图停止刷新，页面保持流畅。']] },
  { id: 'place', title: '把信号源放到墙上', minutes: 3,
    lead: '窗口就是放在墙上的信号源。每个信号源在信号源页面添加一次，之后可以用于任意多个窗口和布局。',
    shots: [{ img: 'place', cap: '在列表中选中的一路摄像机：其画面、地址和状态显示在上方的预览中。', pins: [
      '<b>选中的信号源。</b>使用前点击信号源名称，检查其画面和信号。',
      '<b>⟦Add to wall⟧。</b>把它放到墙上最空的显示屏或网格单元中。',
      '<b>拖动或 +。</b>把信号源拖到墙上您想要的确切位置，或按 <b>+</b> 放到最空的位置。只要 ⟦Live⟧ 开启，新窗口会立即上墙。'] }],
    steps: [
      ['找到信号源', '在搜索框中输入其名称的一部分，或按类型，例如 <b>⟦Cameras⟧</b>。缩略图上的绿点表示该信号源有画面。'],
      ['放到墙上', '把它拖到墙上，按旁边的 <b>+</b>，或双击它。要替换某个窗口显示的内容，把信号源拖放到该窗口上即可。'],
      ['调整大小', '拖动窗口的四角，或双击窗口使其铺满所在显示屏（再双击：铺满整面墙）。', '', '#windows']],
    tips: [['⭐', '给每天都要用的信号源点 ☆。之后列表顶部的 ★ 只显示它们。']] },
  { id: 'windows', title: '移动、调整和排列窗口', minutes: 4,
    lead: '点击窗口即可选中。拖动可移动，拖动四角可调整大小。其设置在右侧打开。',
    shots: [{ img: 'window', cap: '选中的窗口“Main gate”：墙上显示其边框，右侧显示其设置。', pins: [
      '<b>选中的窗口。</b>拖动可移动，拖动一角可调整大小。<kbd>Shift</kbd> 保持比例，<kbd>Alt</kbd> 自由放置。',
      '<b>吸附。</b>拖动时窗口会吸附到整块显示屏、二分之一、四分之一或网格。选择 <b>⟦Snap off⟧</b> 可自由放置。',
      '<b>信号源。</b>不移动窗口，直接更换它显示的内容。',
      '<b>位置和大小。</b>以墙面像素为单位。<b>⟦Fit to display⟧</b> 和 <b>⟦Full wall⟧</b> 一键完成。',
      '<b>锁定。</b>锁定的窗口不会被误移动、误调整或误删除。',
      '<b>层级。</b>窗口重叠时哪个在前面。',
      '<b>⟦Done⟧。</b>返回布局设置。'] }],
    more: `<h3>快捷键</h3><table class="t"><tr><th>按键</th><th>作用</th></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>Z</kbd> / <kbd>Ctrl</kbd>+<kbd>Y</kbd></td><td>撤销 / 重做</td></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>C</kbd> / <kbd>Ctrl</kbd>+<kbd>V</kbd></td><td>复制和粘贴窗口，也可粘贴到其他布局</td></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>D</kbd></td><td>复制一份</td></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>A</kbd></td><td>全选</td></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>G</kbd>（加 <kbd>Shift</kbd>：取消组合）</td><td>组合窗口，使它们一起移动</td></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>L</kbd></td><td>锁定</td></tr>
      <tr><td><kbd>Delete</kbd></td><td>移除窗口（信号源仍保留在信号源页面）</td></tr>
      <tr><td>方向键（加 <kbd>Shift</kbd>）</td><td>微移 10 像素（100 像素）</td></tr></table>
      <p><b>双击</b>窗口可铺满它所覆盖的网格单元（已设置网格时），再双击铺满所在显示屏，再双击铺满整面墙。继续双击会回到所在显示屏，再回到它的单元。按住 <b>Shift</b> 双击可铺满周围的空闲区域。按住 <b>Shift</b> 或 <b>Ctrl</b> 点击，或在空白墙面上拖动，可以选中多个窗口；此时面板提供对齐、相同大小和组合。</p>`,
    tips: [['💡', '完整的快捷键列表始终位于布局设置底部的 <b>⟦Shortcuts⟧</b> 中。']] },
  { id: 'window-settings', title: '窗口设置：画面、标签、边框、声音', minutes: 4,
    lead: '每个窗口都有自己的设置。它们只改变此布局中的这个窗口，信号源本身保持不变。',
    shots: [{ img: 'window-settings', cap: '窗口的设置：外观、画面、标签和边框。', pins: [
      '<b>⟦Appearance⟧。</b>画面形状（拉伸、加黑边适应或裁剪填充）、旋转、左右镜像、上下翻转和不透明度。',
      '<b>⟦Picture⟧。</b>亮度、对比度、饱和度、色温、锐度等。',
      '<b>⟦Label⟧。</b>在窗口一角显示信号源名称或您自己的文字。',
      '<b>⟦Border⟧。</b>彩色边框及其宽度。<b>⟦Flash the border (alarm)⟧</b> 可引起注意，例如告警时。'] },
      { img: 'window-settings-2', cap: '其余设置，在更下方。', pins: [
      '<b>⟦Sound⟧。</b>在墙上播放此窗口的声音并设置音量。',
      '<b>⟦Split and carousel⟧。</b>把一个窗口分成 2、3、4 或 9 部分，或让它轮流显示多个信号源。',
      '<b>⟦Crop and zoom…⟧</b> 只显示画面的一部分，例如摄像机的一角。',
      '<b>⟦Remove window⟧。</b>把窗口从此布局中移除。'] }],
    steps: [
      ['裁剪并放大画面', '选中窗口，按 <b>⟦Crop and zoom…⟧</b>。把框拖到您想要的部分上，按 <b>⟦Apply⟧</b>。还可以把裁剪保存为该信号源的默认设置，之后该信号源的每个新窗口都以相同的裁剪开始。'],
      ['把外观保存为样式', '设置好喜欢的边框和标签，然后按 <b>⟦Save as style…⟧</b>。之后可从 <b>⟦Style⟧</b> 一键应用到其他窗口。']],
    tips: [['🔈', '通常只有一两个窗口播放声音。⟦Sound⟧ 下的 <b>⟦Wall volume⟧</b> 设置整面墙的音量。']] },
  { id: 'quick-grid', title: '快速布局和网格', minutes: 4,
    lead: '一键排列多个窗口，或把整面墙或一块显示屏分成均等的单元，让窗口吸附其中。',
    shots: [{ img: 'quick-layouts', cap: '⟦Quick layouts⟧：墙上已有的窗口被排入单元，最大的窗口进入最大的单元。', pins: [
      '<b>⟦Layout over⟧。</b>整面墙、每块显示屏或某一块显示屏。',
      '<b>排列方式。</b>一键排列窗口。⟦Undo⟧ 可全部恢复。',
      '<b>⟦Edit cells…⟧</b> 绘制您自己的单元排列。',
      '<b>⟦Fill empty cells…⟧</b> 为仍然空着的单元选择信号源。'] },
      { img: 'grid', cap: '⟦Grid⟧：这里每块显示屏被分成 2 × 2，四路摄像机填满单元。', pins: [
      '<b>⟦Grid over⟧。</b>显示屏（每块单独）或整面墙。',
      '<b>⟦Which displays⟧。</b>所有显示屏，或只有一块，因此可以混合使用网格。',
      '<b>⟦Columns⟧ 和 ⟦Rows⟧。</b>单元的数量。',
      '<b>填充网格。</b>按您希望在单元中出现的顺序勾选信号源。',
      '<b>⟦Apply⟧。</b>把网格（和信号源）放到墙上。'] }],
    steps: [
      ['创建网格', '按 <b>⟦Grid…⟧</b>，选择网格的位置，设置列数和行数，然后按 <b>⟦Apply⟧</b>。'],
      ['一次填满', '按 ⟦Apply⟧ 之前，在 <b>⟦Fill the grid with these sources, in the order you tick them⟧</b> 下按您想要的顺序勾选信号源。'],
      ['混合网格', '在另一块显示屏上再次使用 ⟦Grid…⟧：例如把第 7 块显示屏分成 2 × 2 显示四路摄像机，其他显示屏保持整屏。']],
    tips: [['🧲', '即使关闭吸附，网格也会保留：双击窗口可铺满它覆盖的单元，双击信号源可把它放进最空的单元。']] },
  { id: 'message', title: '墙上消息', minutes: 2,
    lead: '消息是覆盖在墙上所有内容之上的文字条，用于通知和紧急情况。无需更换布局。',
    shots: [{ img: 'message', cap: '编写消息。', pins: [
      '<b>消息。</b>文字，显示在墙上所有内容之上。',
      '<b>⟦Kind⟧。</b>⟦Information (blue)⟧、⟦Warning (amber)⟧ 或 ⟦Emergency (red)⟧。',
      '<b>⟦Where⟧。</b>底部、顶部或中间的文字条，或全屏。',
      '<b>⟦Show on⟧。</b>在每块显示屏上重复，或在整面墙上显示一条消息。',
      '<b>自动撤下。</b>多少分钟后自动消失（0 = 有人清除时）。',
      '<b>⟦Show it⟧。</b>立即上墙。'] },
      { img: 'message-wall', cap: '墙上的消息，以及顶栏中的“⟦Message on the wall⟧”。', pins: ['<b>⟦Message on the wall⟧。</b>有消息时显示。点击即可撤下消息。', '<b>消息。</b>这里是横跨整面墙底部的警告条。'] }],
    tips: [['🚨', '告警可以自动显示紧急消息，例如火警面板调用 Wall Pro 时。请参阅 <a href="#alarms">⟦Alarms⟧</a>。']] },
  { id: 'routing', title: '路由：两次点击切换画面', minutes: 3,
    lead: '路由在不移动任何内容的情况下更换窗口显示的画面。适合只在固定布局中切换画面的操作员，以及管理多面墙的控制台。',
    shots: [{ img: 'routing', cap: '⟦Routing⟧，⟦Wall view⟧：已选中 3 号窗口，等待信号源。', pins: [
      '<b>⟦Wall view⟧ 或 ⟦Matrix⟧。</b>两种路由方式：在墙面示意图上，或在矩阵中。',
      '<b>墙面。</b>墙上布局的所有窗口，按阅读顺序编号。点击一个即可选中。控制器的每面墙都显示在这里。',
      '<b>选中的窗口。</b>等待新的信号源。',
      '<b>信号源。</b>点击一个即可发送到选中的窗口，或把它拖到任意窗口上。'] },
      { img: 'routing-matrix', cap: '⟦Routing⟧，⟦Matrix⟧：信号源在左侧，窗口在顶部。', pins: ['<b>⟦Matrix⟧。</b>圆点表示哪个信号源在哪个窗口。点击单元格即可把该信号源发送到该窗口。'] }],
    tips: [['🎛', '中控系统用 <code>ROUTE</code> 命令也能做到，窗口编号相同。请参阅 <a href="#api">API 和控制</a>。']] }
]},
{ group: '布局和计划', icon: '🧩', topics: [
  { id: 'layouts', title: '使用布局', minutes: 4,
    lead: '布局是已保存的窗口排列。调用布局会一步替换墙上的内容，并带有短暂的淡入淡出。',
    shots: [{ img: 'layouts', cap: '⟦Layouts and schedules⟧：演示场所的布局及其文件夹。', pins: [
      '<b>⟦New layout⟧ 和 ⟦Import…⟧。</b>从空墙或当前布局的副本开始新布局，或载入从本控制器或其他控制器导出的布局文件。',
      '<b>文件夹和筛选。</b>显示某个文件夹、您的收藏，或轮巡中、已计划或已锁定的布局。',
      '<b>一个布局。</b>其窗口的小图、描述和文件夹。<b>⟦On the wall⟧</b> 标出当前在墙上的布局。',
      '<b>⟦Recall to wall⟧。</b>把布局放到墙上。',
      '<b>⟦Edit⟧、⟦Duplicate⟧、⟦Delete⟧。</b>⟦Edit⟧ 在 ⟦Wall control⟧ 中打开它。当前在墙上的布局不能删除。',
      '<b>⋯</b> 移到文件夹、导出为文件，或锁定使其只有管理员可以更改。'] },
      { img: 'save-as', cap: '⟦Save as…⟧：墙上的排列成为一个新布局。', pins: ['<b>⟦Name⟧。</b>操作员能认出的名字，例如“夜间值守”。', '<b>⟦Description⟧。</b>可选：用途说明。', '<b>⟦Save⟧。</b>新布局在墙上方获得自己的标签。'] }],
    steps: [
      ['保存墙上的内容', '对布局的更改会随时保存。若要保留旧布局，在 ⟦Wall control⟧ 中按 <b>⟦Save as…⟧</b> 并为新排列命名。', 'save-as'],
      ['保持列表整洁', '把布局放进文件夹（⋯ → 移到文件夹），例如 Daily、Security 和 Events，并给最常调用的布局点 ☆。'],
      ['安装后检查接线', '每台控制器都带有三个现成布局：<b>⟦Test pattern⟧</b>、<b>⟦Display numbers⟧</b> 和 <b>⟦Meeting room⟧</b>。⟦Display numbers⟧ 显示每块显示屏的编号，用于检查每根线缆是否接到正确的屏幕。']],
    tips: [['🔒', '锁定整个团队都依赖的布局。只有管理员可以更改、解锁或删除已锁定的布局。']] },
  { id: 'schedules', title: '布局轮巡、计划和维护', minutes: 4,
    lead: '轮流显示布局，按时间切换墙面，并在计划内的工作期间暂停告警。计划在控制器上运行，即使没有打开浏览器也照常执行。',
    shots: [{ img: 'schedules', cap: '演示场所 ⟦Layouts and schedules⟧ 页面的下半部分。', pins: [
      '<b>⟦Layout tour⟧。</b>勾选布局，设置每个布局的秒数，按 <b>⟦Start tour⟧</b>。手动调用布局会停止轮巡。',
      '<b>⟦Schedules⟧。</b>做什么、哪几天、几点。开关可暂停计划而不删除它。',
      '<b>新计划。</b>选择要执行的操作（布局、打开或关闭屏幕、控制命令、录像、重启或关机）、日期和时间，然后按 <b>⟦Add schedule⟧</b>。',
      '<b>⟦Maintenance⟧。</b>在若干分钟内暂停健康警报和信号告警，或每周在固定时间暂停。所有内容仍会写入事件日志。'] }],
    steps: [
      ['每天早上切换墙面', '在 ⟦Schedules⟧ 下选择布局（例如 Day shift）、<b>⟦Mon–Fri⟧</b> 和 <b>07:00</b>，然后按 <b>⟦Add schedule⟧</b>。'],
      ['夜间关闭屏幕', '选择 <b>⟦Turn screens off⟧</b>、日期和时间。再为早上添加一个 <b>⟦Turn screens on⟧</b> 的计划。'],
      ['其他日期', '⟦Every day⟧、⟦Mon–Fri⟧、⟦Sat–Sun⟧、每周某一天、每月的某几天（例如 1 号和最后一天），或某个日期执行一次。']],
    tips: [['🕒', '计划以控制器的时钟为准。如果计划在错误的时间执行，请在 <b>⟦System⟧</b> 中检查时钟。']] }
]},
{ group: '信号源', icon: '🎥', topics: [
  { id: 'sources', title: '信号源页面', minutes: 3,
    lead: '信号源是墙上可以显示的任何内容。每个信号源只需添加一次，之后可用于任意多个窗口和布局。',
    shots: [{ img: 'sources', cap: '演示场所的 ⟦Sources⟧。', pins: [
      '<b>添加信号源。</b>上传视频、图片或 PDF，从文件导入信号源，在网络中查找摄像机，或手动添加任何类型的信号源。',
      '<b>筛选。</b>全部、当前在墙上、需要关注（无信号）或不在任何墙上。',
      '<b>搜索和文件夹。</b>按名称、地址或文件夹查找。<b>⟦Live previews⟧</b> 保持缩略图实时刷新。',
      '<b>一个信号源。</b>其画面、类型、地址、格式和状态。',
      '<b>⟦Use⟧、⟦Edit⟧、⟦Delete⟧、⋯</b> ⟦Use⟧ 打开 ⟦Wall control⟧ 并准备好放置该信号源；⋯ 中有复制、移到文件夹和导出。'] }],
    more: `<h3>信号源类型</h3><table class="t"><tr><th>类型</th><th>用途</th><th>需要填写</th></tr>
      <tr><td><b>IP 视频流或摄像机</b></td><td>监控摄像机、编码器、IPTV（RTSP、HLS、UDP、SRT）</td><td>流地址，可选备用地址</td></tr>
      <tr><td><b>⟦Web page⟧</b></td><td>仪表板、地图、网页应用</td><td>网址、尺寸、缩放、刷新</td></tr>
      <tr><td><b>⟦Another PC's screen (VNC)⟧</b></td><td>通过网络显示工作站的屏幕</td><td>地址和 VNC 密码</td></tr>
      <tr><td><b>⟦Remote desktop (RDP)⟧</b></td><td>Windows 电脑或服务器会话</td><td>地址、用户、密码、尺寸</td></tr>
      <tr><td><b>⟦HDMI / SDI capture input⟧</b></td><td>接入控制器采集卡的任何设备</td><td>无需填写：输入会自动出现</td></tr>
      <tr><td><b>本机的应用窗口或显示器</b></td><td>在控制器上运行的程序</td><td>窗口标题的一部分，或显示器</td></tr>
      <tr><td><b>⟦Video, image or PDF file⟧</b></td><td>从控制器播放的媒体</td><td>文件</td></tr>
      <tr><td><b>⟦Clock⟧</b>、<b>⟦Text ticker⟧</b></td><td>时间和日期；滚动文字或新闻标题</td><td>格式和颜色；文字或 RSS 地址</td></tr>
      <tr><td><b>信号源轮换</b></td><td>在一个窗口中轮流显示多个信号源</td><td>信号源及每个的秒数</td></tr></table>
      <p><b>操作员电脑</b>（Hipersign Operator 应用）是许可证附加功能。来自笔记本电脑和手机的<b>无线共享</b>（浏览器、AirPlay、Miracast）属于 Meet Pro。</p>`,
    tips: [['🗂', '勾选多个信号源，可一起移到文件夹或一起导出。<b>⟦Import…⟧</b> 载入从其他控制器导出的信号源。'],
      ['⚠️', '删除信号源会把它从所有使用它的布局中移除。']] },
  { id: 'add-source', title: '添加摄像机、电脑或网页', minutes: 3,
    lead: '按 ⟦Add source⟧，为信号源起一个操作员能认出的名字，选择类型，并填写地址。',
    shots: [{ img: 'add-source', cap: '通过流地址添加一路摄像机。', pins: [
      '<b>⟦Name⟧。</b>例如摄像机的位置：“正门”。',
      '<b>⟦Type⟧。</b>下面的字段会随之变化。',
      '<b>⟦Stream address⟧。</b>摄像机的 RTSP 地址（见摄像机手册或其网页），或 HLS、UDP、SRT 地址。',
      '<b>备用地址。</b>可选：主视频流失败时使用。',
      '<b>⟦Transport⟧ 和重连。</b>TCP 是稳妥的选择。视频流会在您设定的秒数后自动重连。',
      '<b>⟦Add source⟧。</b>信号源已可以上墙。'] }],
    steps: [
      ['一次添加多路摄像机', '大多数 IP 摄像机支持 ONVIF：在信号源页面按 <b>⟦Find cameras⟧</b>，Wall Pro 会在网络中找到它们并为您读取流地址。您只需输入摄像机的用户名和密码。'],
      ['电脑屏幕', '选择 <b>⟦Another PC\'s screen (VNC)⟧</b> 或 <b>⟦Remote desktop (RDP)⟧</b>，输入电脑的地址。之后可以在控制台中用 <b>⟦Control⟧</b> 操作那台电脑，同时墙上继续显示它。'],
      ['视频、图片或 PDF', '在信号源页面按 <b>⟦Upload video, image or PDF⟧</b> 并选择文件。PDF 可以在墙上翻页。']],
    tips: [['🎯', '大多数窗口用 1080p 视频流就足够了。4K 视频流请留给横跨多块显示屏的窗口：它们占用的显卡资源要多得多。']] },
  { id: 'cameras', title: '查找摄像机、移动 PTZ 摄像机、控制电脑', minutes: 4,
    lead: '大多数 IP 摄像机支持 ONVIF，因此 Wall Pro 能在网络中找到它们并为您读取流地址。可以平移、俯仰和变焦的摄像机，以及墙上的电脑，都可以在控制台中控制。',
    shots: [{ img: 'find-cameras', cap: '⟦Find cameras⟧：在网络中找到的摄像机。', pins: [
      '<b>找到的摄像机。</b>几秒钟后列出本网络中每台 ONVIF 摄像机的名称、型号和地址。',
      '<b>⟦Add⟧。</b>登录摄像机并将其添加为信号源。',
      '<b>摄像机在其他网络？</b>摄像机位于路由器后面时，输入它的地址。'] },
      { img: 'camera-login', cap: '登录摄像机并选择视频流。', pins: ['<b>用户名和密码。</b>摄像机自己的用户（通常是在摄像机网页中设置的 ONVIF 用户）。', '<b>⟦Sign in to the camera⟧。</b>验证密码并列出视频流。', '<b>⟦Add camera⟧。</b>摄像机成为信号源，可以上墙。'] },
      { img: 'ptz', cap: '在控制台中移动 PTZ 摄像机。', pins: ['<b>摄像机画面。</b>移动时实时显示。', '<b>平移和俯仰。</b>按住箭头即可移动；⌂ 回到初始位置。方向键也可以使用。', '<b>变焦。</b>− 和 +（或 − 和 + 键）。', '<b>⟦Presets⟧。</b>跳转到保存的视角。输入名称并按 ⟦Save⟧ 保存当前视角。'] }],
    steps: [
      ['查找并添加摄像机', '在 <b>⟦Sources⟧</b> 页面按 <b>⟦Find cameras⟧</b>，按摄像机旁的 <b>⟦Add⟧</b>，输入用户名和密码，按 <b>⟦Sign in to the camera⟧</b>，然后按 <b>⟦Add camera⟧</b>。'],
      ['移动 PTZ 摄像机', '可移动的摄像机有 <b>⟦Camera⟧</b> 按钮，位于 ⟦Wall control⟧ 的预览和信号源页面中。它会打开摄像机画面，带有方向键、变焦和预置位。'],
      ['控制电脑', 'VNC、RDP 和网页信号源有 <b>⟦Control⟧</b> 按钮。它会打开远程屏幕：先点击画面，再输入。您的键盘和鼠标操作会发送到那台电脑，墙上继续显示它。同一时间只能有一个人控制一台电脑；完成后按 <b>⟦Close⟧</b>。']],
    tips: [['🔐', '摄像机密码只保存在控制器上，绝不会到达操作员的浏览器。']] },
  { id: 'many-cameras', title: '大量摄像机：小画面和第二路码流', minutes: 3,
    lead: '以前摄像机画面总是按完整尺寸解码和绘制，即使窗口很小。两项设置让一台控制器能显示多得多的摄像机。',
    shots: [{ img: 'camera-settings', cap: '⟦Displays⟧：两项摄像机设置。', pins: [
      '<b>⟦Camera pictures⟧。</b>仅与窗口一样大（可接更多摄像机），或始终使用完整画面。',
      '<b>第二路码流。</b>有第二路小码流的摄像机在窗口窄于此值时使用它。'] }],
    steps: [
      ['画面只与窗口一样大', '在 <b>⟦Displays⟧</b> 中，<b>⟦Camera pictures⟧</b> 设为 <b>⟦Only as large as their windows (more cameras)⟧</b>。每个摄像机画面在送到显卡之前先缩小，因此小窗口中的摄像机占用少得多。<b>⟦Always the full picture⟧</b> 关闭此功能。'],
      ['用于小窗口的第二路码流', '大多数 IP 摄像机发送两路码流：主码流（例如 1920×1080）和小码流（例如 640×360）。添加或编辑摄像机时，在 <b>⟦Small second stream for small windows (optional)⟧</b> 中填写小码流；<b>⟦Find cameras⟧</b> 会自动填写。摄像机的所有窗口都较小时屏幕墙显示小码流，一旦有窗口放大就显示主码流。新码流播放前旧画面保持不变，窗口不会变黑。'],
      ['窗口多小算小', '在 <b>⟦Displays⟧</b> 中：<b>⟦Cameras with a second stream use it in windows narrower than, pixels (0 = never)⟧</b>。960 是不错的起点。'],
      ['测量控制器的能力', 'Hipersign 的负载测试工具在笔记本电脑上启动测试摄像机，把 200 路或更多放到屏幕墙上，并报告帧率、处理器、内存和丢失的画面。请 Hipersign 技术支持在您的 V-Server 上运行它。']],
    tips: [['🎯', '快照、录制以及画面冻结和黑屏报警在两路码流下都正常工作。'],
      ['💡', '如果某摄像机的小码流无法启动，屏幕墙保持其主码流，5 分钟后再试小码流。']] },
]},
{ group: '显示屏和声音', icon: '📺', topics: [
  { id: 'displays', title: '墙面设置和输出', minutes: 4,
    lead: '⟦Displays⟧ 页面说明墙有多大，以及由哪些显卡输出驱动。通常在安装墙面时设置一次。',
    shots: [{ img: 'displays', cap: '⟦Displays⟧：演示场所 4 × 2 块显示屏的墙。', pins: [
      '<b>显示屏或 LED 墙。</b>拼接屏和投影机，或通过 LED 控制器或发送卡驱动的 LED 墙。',
      '<b>⟦Wall name⟧ 和 ⟦Display resolution⟧。</b>每块显示屏的分辨率，例如 1920×1080 或 4K。',
      '<b>⟦Columns⟧ 和 ⟦Rows⟧。</b>横向和纵向各有多少块显示屏。',
      '<b>拼缝补偿、淡入淡出、标签。</b>隐藏显示屏边框后面的画面，设置布局之间的淡入淡出，以及窗口标签的大小。',
      '<b>输出。</b>哪块显卡的哪个输出显示哪块显示屏。需要另一块显卡时 Wall Pro 会提示。',
      '<b>⟦Apply to wall⟧。</b>保存设置。窗口随墙面缩放。',
      '<b>⟦Add another wall⟧。</b>同一台控制器上的第二组显示屏，拥有自己的布局。'] }],
    steps: [
      ['检查接线', '调用布局 <b>⟦Display numbers⟧</b>：每块显示屏显示自己的编号。如果有两块调换了，在这里调换它们的输出或调换线缆。'],
      ['在 Windows 中排列显示器', '在 Windows 显示设置中，按与墙面相同的网格排列显示器。'],
      ['多面墙', '按 <b>⟦Add another wall⟧</b>，命名并选择尺寸，然后选择它的输出。在控制台顶部的墙面菜单中选择要操作的墙。']],
    more: `<p><b>EDID</b>（Windows 控制器）设置每个输出向显卡报告的屏幕信息，以及每个采集输入向接入的笔记本电脑或播放器报告的信息。<b>显示节点</b>（附加功能）可以把显示屏放在网络中的任何位置，每块配一台小型 Windows 电脑或 Android 盒子。</p>`,
    tips: [['🖥', '每个输出对应一块显示屏。8 块显示屏的墙需要 8 个输出，例如两块各有 4 个输出的显卡。']] },
  { id: 'screen-power', title: '打开和关闭屏幕', minutes: 2,
    lead: 'Wall Pro 通过网络或 RS232 打开和关闭实体屏幕，可以手动、按计划或在告警开始时执行。大多数专业显示屏和投影机支持其中一种方式。',
    shots: [{ img: 'screen-power', cap: '添加一块要控制开关的屏幕。', pins: [
      '<b>⟦Name⟧。</b>例如“显示屏 1”。',
      '<b>⟦Control⟧。</b>Samsung MDC、LG、PJLink（投影机和许多显示屏）或 Wake-on-LAN（只能开机）。',
      '<b>⟦Connection⟧。</b>通过网络或 RS232。',
      '<b>地址。</b>屏幕的 IP 地址，或它在 RS232 串联链路中的编号。',
      '<b>MAC 地址。</b>可选：让控制器唤醒在待机时关闭网络的屏幕。',
      '<b>⟦Add screen⟧。</b>它会出现在 <b>⟦Screen power⟧</b> 下，带有自己的开关按钮。'] }],
    tips: [['🌙', '添加两个计划：夜间 <b>⟦Turn screens off⟧</b>，早上 <b>⟦Turn screens on⟧</b>，以节省电力。请参阅<a href="#schedules">计划</a>。']] },
  { id: 'led', title: 'LED 控制器', minutes: 2,
    lead: 'Wall Pro 日常运行 LED 墙背后的 NovaStar 控制器：亮度、黑屏、冻结、预设和输入，并带有日间和夜间亮度计划。',
    shots: [{ img: 'led-add', cap: '添加一台 NovaStar 控制器。', pins: [
      '<b>名称和型号。</b>VX Pro、VX、VX4S / NovaPro HD 或 MCTRL 发送盒。',
      '<b>IP 地址。</b>控制器在本网络中的地址（端口按型号自动填写）。',
      '<b>亮度计划。</b>在您勾选的日期、每个时间点设置的亮度，例如白天 80 %、夜间 30 %。',
      '<b>⟦Add⟧。</b>控制器会有自己的卡片，提供亮度、黑屏、冻结、预设和输入。'] }],
    tips: [['🔧', '先用 NovaLCT 设置一次 LED（接收卡、映射、校正）；之后由 Wall Pro 运行，也可通过 Telnet（<code>LED &lt;name&gt; BRIGHTNESS 40</code>）和 API 控制。']] },
  { id: 'audio', title: '墙面声音', minutes: 2,
    lead: '选择哪些窗口播放声音、音量多大，以及通过哪个扬声器播放。',
    shots: [{ img: 'audio', cap: '演示场所的 ⟦Audio⟧。', pins: [
      '<b>⟦Wall output⟧。</b>整面墙的音量、静音，以及使用的扬声器。',
      '<b>窗口声音。</b>打开需要播放声音的窗口；多个窗口会混音。设置优先级后，只播放有画面的最高优先级窗口。',
      '<b>HDMI 输入的声音。</b>把每个采集输入与它的音频输入对应一次。'] }],
    tips: [['🔇', 'RTSP 摄像机和远程屏幕不带声音；旁边会注明。']] }
]},
{ group: '告警、录像和 AI', icon: '🚨', topics: [
  { id: 'alarms', title: '告警', minutes: 5,
    lead: '发生情况时，告警会切换墙面：火警面板或门禁系统调用 Wall Pro、摄像机丢失画面、显示屏断开。告警结束后，之前的布局会恢复。',
    shots: [{ img: 'alarms', cap: '⟦Alarms⟧：当前有一个告警，以及告警规则。', pins: [
      '<b>⟦Add alarm rule⟧。</b>新规则：由什么触发，发生什么。',
      '<b>⟦On now⟧。</b>当前的告警，以及尚无人确认的告警。',
      '<b>规则。</b>每条规则由什么触发、做什么、如何结束。<b>⟦Test⟧</b> 短暂触发它。',
      '<b>来自其他系统。</b>火警面板、门禁、视频管理平台或 SCADA 调用的网址，带有 API 密钥。'] },
      { img: 'alarm-rule', cap: '一条告警规则。', pins: [
      '<b>名称。</b>用于网址和命令中。',
      '<b>⟦Starts when⟧。</b>HTTP 调用或 ALARM 命令、信号源丢失或恢复信号、画面冻结或变黑、显示屏断开，或任何健康警报。',
      '<b>⟦What happens⟧。</b>把某个布局放到墙上，并用闪烁的红框标出信号源。',
      '<b>紧急消息。</b>告警期间横跨整面墙显示。',
      '<b>录像。</b>告警期间录制墙面或被监视的信号源。',
      '<b>⟦Ends⟧。</b>清除时，或若干秒后自动结束。多个告警同时发生时，优先级高的占用墙面。'] }],
    steps: [
      ['告警开始时', '墙面切换，顶栏中闪烁带有告警名称的 <b>⟦Alarm⟧: …</b>，如已设置还会发送警报。点击它即可查看告警。'],
      ['确认和清除', '在 <b>⟦Alarms⟧</b> 页面，<b>⟦Acknowledge⟧</b> 表示有人正在处理；<b>⟦Clear⟧</b> 结束告警并恢复之前的布局。信号类告警在画面恢复时自动结束。'],
      ['从其他系统触发', '大多数火警面板、门禁、视频管理平台（Milestone、Genetec、Hikvision）和 SCADA 系统都能调用网址。从告警页面复制网址；加上 <code>&amp;state=clear</code> 可结束告警。通过 Telnet 或 RS232：<code>ALARM Fire zone 3</code>。']],
    tips: [['🛠', '进行计划内工作时，在 ⟦Layouts & schedules⟧ 中启动 <b>⟦Maintenance⟧</b>：信号告警和警报保持静默，所有内容仍会记录。']] },
  { id: 'recordings', title: '录制墙面', minutes: 3,
    lead: '录制整面墙、墙的一部分或一个信号源（即使它不在墙上）。视频以 MP4 格式保存在控制器上。',
    shots: [{ img: 'record', cap: '开始录像。', pins: [
      '<b>录制内容。</b>整面墙、墙的一部分（拖动框选）或一个信号源。',
      '<b>名称。</b>可选，便于以后查找。',
      '<b>⟦Stop after⟧。</b>直到有人停止，或 15 分钟到 24 小时后。',
      '<b>⟦Quality⟧。</b>低、标准或高（文字清晰，文件更大）。',
      '<b>⟦Start recording⟧。</b>录像在控制器上运行，即使没有人打开页面。'] },
      { img: 'recordings', cap: '⟦Recordings⟧：列表、已用空间，以及保存位置和方式。', pins: [
      '<b>墙面截图和 ⟦Record…⟧。</b>当前墙面的 PNG 图片，或新录像。',
      '<b>正在录制、已保存、空间。</b>正在录制的内容和剩余空间。',
      '<b>录像列表。</b>播放、下载、重命名、保留，或在墙上回放。',
      '<b>位置和方式。</b>文件夹（最好用第二块硬盘）、画质、帧率和文件长度。',
      '<b>⟦Clean-up⟧。</b>删除超过若干天的录像，或把文件夹控制在一定大小以内。标记为保留的录像永远不会被删除。'] }],
    tips: [['💾', '1080p 录像每小时约 2.3 GB。硬盘快满时，剩余 500 MB 时停止录像并发送警报。'],
      ['📸', '有内容正在录制时，顶栏中会显示 REC 标记。计划和告警也可以录像。']] },
  { id: 'wallai', title: '控制室私有 AI', minutes: 4,
    lead: '私有 AI 只在控制器（或您自己的 Hipersign AI 电脑）上运行。不联网、不上云：视频、语音和数据绝不离开您的场所。每条命令都以建议的形式返回，由您决定是否应用。',
    shots: [{ img: 'wallai', cap: '控制室私有 AI。', pins: [
      '<b>私有，离线运行。</b>AI 的状态和附加功能许可证。它是按年订阅的附加功能，试用期间可以试用。',
      '<b>⟦Command the wall⟧。</b>用英语或阿拉伯语输入或说出要显示的内容，例如“Show cameras 1 to 4 on the left half”。',
      '<b>⟦Ask the control room⟧。</b>关于发生了什么的问题，根据事件日志统计：“今天哪些摄像机故障最多？”',
      '<b>⟦Reports⟧。</b>立即生成交接班报告，或在设定时间自动生成。事件结束时会自动写出事件报告。'] }],
    more: `<h3>硬件要求</h3><table class="t"><tr><th>功能</th><th>硬件</th></tr>
      <tr><td><b>基础私有 AI</b>：常用墙面命令、统计回答、事件、报告</td><td>任何控制器；无需 AI 模型</td></tr>
      <tr><td><b>文本 AI</b>：自由措辞、摘要</td><td>16 GB 或以上内存（建议 32 GB 和 8 GB 显卡）</td></tr>
      <tr><td><b>语音 AI</b>：语音命令</td><td>16 GB 或以上内存</td></tr>
      <tr><td><b>视觉</b>：监看摄像机、搜索录像</td><td>额外一块 12 GB 或以上的 NVIDIA 显卡，或一台 Hipersign AI 电脑</td></tr></table>
      <p>当墙面变慢或电脑过载时，<b>负载保护</b>会关闭最耗资源的 AI 功能，并在这里、事件日志中和通过警报告知您。</p>`,
    tips: [['✅', 'AI 绝不会自行更改墙面：它先显示将要做什么，由您按应用。']] }
]},
{ group: '设置', icon: '⚙️', topics: [
  { id: 'users', title: '用户和访问', minutes: 4,
    lead: '为每个人创建自己的账户。角色决定一个人能更改什么；访问权限决定他能使用哪些信号源和布局。',
    shots: [{ img: 'users', cap: '演示场所的 ⟦Users and access⟧。', pins: [
      '<b>⟦Add user⟧。</b>新账户及其初始密码。',
      '<b>账户列表。</b>角色、访问权限、组、上次登录和状态。<b>⟦Edit⟧</b> 修改某人；可以停用账户而不删除。',
      '<b>⟦Sign-in⟧。</b>所有人使用两步登录，或通过 Active Directory 登录。',
      '<b>⟦Security⟧。</b>其他电脑只能使用 HTTPS、空闲时自动退出、密码规则，以及密码错误后锁定。'] },
      { img: 'user-edit', cap: '编辑一名操作员：她可以使用的内容。', pins: [
      '<b>姓名、登录名、密码。</b>在这里输入的新密码会替换旧密码。',
      '<b>⟦Role⟧。</b>⟦Administrator⟧、⟦Editor⟧、⟦Operator⟧ 或 ⟦API client⟧（用于中控系统）。',
      '<b>⟦What they may use⟧。</b>所有信号源和布局，或只有部分。他们只能看到和控制这些。',
      '<b>⟦May start recordings⟧。</b>取消勾选即取消录像权限。',
      '<b>⟦Account active⟧。</b>取消勾选即禁止此人登录，同时保留其历史记录。'] }],
    tips: [['🏢', '<b>⟦Single sign-on⟧</b> 让人们使用 Microsoft 365、Google Workspace 或其他企业账户登录；其所属组决定角色。'],
      ['🧭', '<b>⟦Menus for roles⟧</b> 设置每个角色初始的菜单。它不会改变角色可以打开的内容。']] },
  { id: 'licence', title: '许可证和功能', minutes: 2,
    lead: '本控制器许可证包含的内容、已购买的内容和附加功能，直接从许可证中读取。',
    shots: [{ img: 'licence', cap: '⟦Licence & features⟧。', pins: [
      '<b>客户和机器 ID。</b>机器 ID 标识这台电脑；Hipersign 据此制作许可证。',
      '<b>Wall Pro。</b>版本（Standard 或 Plus）及其包含的每项功能。',
      '<b>附加功能。</b>单独销售：操作员电脑、显示节点、控制室 AI。<b>⟦Request a quote⟧</b> 向 Hipersign 询价。',
      '<b>⟦Print / PDF⟧。</b>一页可发送给供应商的文档。'] }],
    steps: [
      ['激活许可证', '在 <b>⟦System⟧</b> → <b>⟦Licence⟧</b> 中按 <b>⟦Activate online⟧</b>。没有网络时，按 <b>⟦No internet?⟧</b> 并把机器 ID 发给 Hipersign，然后按 <b>⟦Add licence key⟧</b>。']],
    tips: [['⏳', '新控制器有 30 天包含全部功能的试用期。许可证或试用期结束后，墙面继续工作，并显示“未授权”标记。']] },
  { id: 'eventlog', title: '事件日志', minutes: 2,
    lead: '人员、计划、中控系统和控制器本身所做的每项更改都会写入事件日志，并记录是谁在何时所做。',
    shots: [{ img: 'eventlog', cap: '演示场所的事件日志。', pins: [
      '<b>⟦Download CSV⟧。</b>把日志下载为表格文件。',
      '<b>类别。</b>只显示布局、信号源、告警、用户、引擎等。',
      '<b>事件。</b>时间、操作人、类别、发生了什么以及结果。'] }],
    tips: [['🔎', '想知道谁改了墙面？选择 <b>⟦Layout⟧</b> 或 <b>⟦Window⟧</b>。摄像机有问题？选择 <b>⟦Source⟧</b>。']] },
  { id: 'system', title: '系统、更新和备份', minutes: 4,
    lead: '⟦System⟧ 页面显示控制器的健康状况，并包含其设置：更新、许可证、时钟、中控系统、备份、警报和 SNMP。',
    shots: [{ img: 'system', cap: '⟦System⟧ 页面的顶部。', pins: [
      '<b>⟦Wall engine⟧。</b>绘制墙面的程序：状态、显卡、帧率和视频播放。墙面停止时按 <b>⟦Restart wall engine⟧</b>。',
      '<b>⟦Health⟧。</b>处理器、内存、显卡、硬盘和运行时长。',
      '<b>⟦Updates⟧。</b>已安装的版本；上传更新包（.wpu）。',
      '<b>语言和许可证。</b>控制器的语言，以及许可证状态和机器 ID。'] }],
    more: `<h3>页面下方</h3><table class="t"><tr><th>卡片</th><th>作用</th></tr>
      <tr><td><b>⟦Central management⟧</b></td><td>向中央控制台报告，或成为中央控制台（增加 ⟦Sites⟧ 页面）。</td></tr>
      <tr><td><b>⟦Clock⟧</b></td><td>时间服务器；计划以此时钟为准。</td></tr>
      <tr><td><b>⟦Control server⟧</b></td><td>从其他电脑访问控制台的地址，以及数据文件夹。</td></tr>
      <tr><td><b>⟦Control systems⟧</b></td><td>API 密钥、Telnet 端口和密码、RS232 端口和波特率。</td></tr>
      <tr><td><b>⟦Control room⟧</b></td><td>被占用的墙何时释放，以及谁可以接管。</td></tr>
      <tr><td><b>⟦Backup and restore⟧</b></td><td>下载所有设置的备份；在本控制器或新控制器上恢复。</td></tr>
      <tr><td><b>⟦Alerts⟧</b></td><td>输入、引擎、屏幕或硬件出现问题时发送邮件和 webhook。</td></tr>
      <tr><td><b>⟦SNMP monitoring⟧</b></td><td>供网络监控系统使用；出现问题时发送 trap。</td></tr>
      <tr><td><b>⟦Diagnose and maintenance⟧</b></td><td>检查这台电脑、生成供技术支持使用的诊断文件、维护模式、停止引擎。</td></tr></table>`,
    tips: [['💾', '墙面设置完成后以及重大更改后，下载一份备份，并保存在控制器以外的地方。']] },
  { id: 'api', title: 'API 和中控系统', minutes: 3,
    lead: 'Crestron、AMX、Extron、视频管理平台或您自己的软件都可以控制墙面：同样的命令可以在控制台、Telnet、RS232 中使用，也可以通过带 API 密钥的 HTTP 使用。',
    shots: [{ img: 'api', cap: '⟦API & control⟧。', pins: [
      '<b>命令控制台。</b>输入命令（试试 <code>HELP</code>）并按运行。',
      '<b>现成的命令。</b>调用布局、运行任意命令、把信号源添加到显示屏、设置音量。每条命令都可以在这里运行，或复制为 HTTP 调用或命令。',
      '<b>⟦Developer kit⟧。</b>API 参考、OpenAPI 文件、Python、JavaScript 和 C# 客户端，以及 SNMP MIB。',
      '<b>⟦Webhooks⟧。</b>发生情况时通知其他系统，使用带签名的 JSON 调用。'] }],
    more: `<h3>常用命令</h3><table class="t"><tr><th>命令</th><th>作用</th></tr>
      <tr><td><code>LAYOUT RECALL "Day shift"</code></td><td>把布局放到墙上</td></tr>
      <tr><td><code>LAYOUT LIST</code></td><td>列出布局</td></tr>
      <tr><td><code>ROUTE 3 "Main gate"</code></td><td>在 3 号窗口显示一个信号源</td></tr>
      <tr><td><code>AUDIO VOLUME 60</code>、<code>AUDIO MUTE</code></td><td>墙面音量和静音</td></tr>
      <tr><td><code>ALARM Fire zone 3</code>、<code>ALARMS?</code></td><td>触发告警；列出告警</td></tr>
      <tr><td><code>STATUS?</code></td><td>控制器的状态</td></tr></table>`,
    tips: [['🔑', 'API 密钥位于 <b>⟦System⟧</b> → <b>⟦Control systems⟧</b>。如果不慎泄露，请生成新密钥；旧密钥随即失效。']] },
  { id: 'sites', title: '站点：在一个控制台管理多台控制器', minutes: 2,
    lead: '一台控制器可以作为所有其他控制器的中央控制台，跨越多个站点：查看它们的状态、问题、会议室使用情况和事件，并向它们统一推送更新。',
    shots: [{ img: 'sites', cap: '演示场所中央控制台的 ⟦Sites⟧，有一台控制器正在报告。', pins: [
      '<b>⟦Add a controller⟧。</b>生成一次性代码。在另一台控制器上打开 ⟦System⟧ → ⟦Central management⟧，输入本控制台的地址和代码。',
      '<b>标签页。</b>控制器、会议室使用、事件、共享信号源和更新。',
      '<b>一台控制器。</b>它的站点、状态、墙面和问题。可以从这里打开它自己的控制台。'] }],
    steps: [['把本控制器设为中央控制台', '在 <b>⟦System⟧</b> → <b>⟦Central management⟧</b> 中勾选<b>将此服务器用作中央控制台</b>并按 ⟦Save⟧。菜单中会出现 <b>⟦Sites⟧</b> 页面。']],
    tips: [['🏷', '站点功能属于 Wall Pro Plus。']] },
  { id: 'redundant-pair', title: '冗余对：备用控制器', minutes: 5,
    lead: '两台 V-Server 驱动同一屏幕墙。主控制器接每块屏幕的第一个输入，备用控制器接第二个。主控制器一旦停止绘制，备用控制器在约 10 秒内把屏幕切换到自己的输入并继续工作。',
    shots: [{ img: 'pair', cap: '⟦System⟧：配对前的 ⟦Redundant pair⟧ 卡片。', pins: [
      '<b>⟦Redundant pair⟧。</b>配对后显示角色、两条链路和上次复制设置的时间。',
      '<b>生成配对码。</b>在主控制器上按它。',
      '<b>加入主控制器。</b>在备用控制器上按它，并输入地址和代码。'] },
      { img: 'screen-inputs', cap: '一块屏幕及其两个输入。', pins: [
      '<b>控制。</b>Samsung MDC、LG 或 PJLink 可以切换输入。',
      '<b>⟦Input of the main controller⟧。</b>例如 HDMI 1。',
      '<b>备用控制器的输入。</b>例如 HDMI 2。',
      '<b>为它供信号的输出。</b>可选：该输出故障时，备用控制器只接管这块屏幕。'] }],
    steps: [
      ['把两台控制器都接到屏幕', '每块屏幕都连接两台控制器：主控制器接一个输入（例如 HDMI 1），备用控制器接另一个（例如 HDMI 2）。两台都接入网络，如有可能再通过第二根线缆或第二个网络互连（第二条链路）：这样仅一个网络故障时备用控制器不会接管。'],
      ['设置屏幕的输入', '在 <b>⟦Displays⟧</b> → <b>⟦Screen power⟧</b> 中编辑每块屏幕：选择 Samsung MDC、LG 或 PJLink 控制，然后设置 <b>⟦Input of the main controller⟧</b> 和 <b>⟦Input of the backup controller (redundant pair)⟧</b>。设置 <b>⟦Controller output that feeds it (optional)⟧</b> 后，主控制器某个输出故障时，备用控制器只接管那块屏幕。<b>⟦Input⟧</b> 列显示每块屏幕报告的输入，并有 <b>⟦Main⟧</b> 和 <b>⟦Backup⟧</b> 按钮用于试切。'],
      ['配对', '在主控制器上打开 <b>⟦System⟧</b> → <b>⟦Redundant pair⟧</b>，按 <b>⟦This is the main controller: make a pairing code⟧</b>。在备用控制器上按 <b>⟦This is the backup: join a main controller⟧</b>，输入主控制器的地址（及其经第二条链路的地址）和 8 位代码。代码只能用一次，有效 10 分钟。'],
      ['全部复制', '备用控制器获得主控制器的全部设置（包括摄像机密码）：源、布局、计划、报警、用户和屏幕，任何更改约一秒内同步。待命期间，其控制台显示提示条且不接受更改：请在正在驱动屏幕墙的控制器上修改。'],
      ['测试', '按 <b>⟦Test takeover⟧</b>：待命控制器就像另一台已故障一样接管屏幕墙。检查屏幕后，按 <b>⟦Return the wall to the main controller⟧</b>。'],
      ['故障之后', '备用控制器驱动屏幕墙，运行计划、报警和录制，并发出警报。它不会自行交回屏幕墙：主控制器修好后，按 <b>⟦Return the wall to the main controller⟧</b>。同一时间只有一台控制器驱动屏幕墙。']],
    tips: [['🌐', '<b>⟦Shared address for operators and keypads (optional)⟧</b>：一个 IP 地址，随驱动屏幕墙的控制器移动，操作员和控制系统始终使用同一个地址。'],
      ['🏷', '冗余对属于 Wall Pro Plus。备用控制器需要自己的许可证。'],
      ['📋', '每次接管和交回都记录在事件日志中，以及冗余对卡片的 <b>⟦Events⟧</b> 下。']],
    faq: [['两台控制器之间的网络故障了，会两台同时驱动屏幕墙吗？', '不会。有两条链路时，只有当主控制器在两条链路上都无应答，或有应答但未绘制时，备用控制器才接管。只有一条链路故障时，什么都不变。']] },
]},
{ group: '帮助', icon: '🛟', topics: [
  { id: 'troubleshooting', title: '故障排除', minutes: 4,
    lead: '常见问题，以及首先要检查什么。大多数答案都从 ⟦System⟧ 开始，⟦🩺 Diagnose⟧ 可以一键检查整台控制器。',
    faq: [
      ['摄像机显示黑屏或“无信号”', '打开 <b>⟦Sources⟧</b> 并选择 <b>⟦Needs attention⟧</b>。检查摄像机在网络上是否有响应，以及其流地址和密码（⟦Edit⟧）。尝试用 TCP 代替 UDP。如果摄像机有第二路码流，添加备用地址。'],
      ['墙面不变化', '检查 ⟦Wall control⟧ 中的 <b>⟦Live⟧</b> 是否开启（预览模式要等按 <b>⟦Take to wall⟧</b>）。如果有人占用了墙，顶部会显示是谁；管理员可以接管。在 ⟦System⟧ 中检查墙面引擎是否在<b>运行</b>，或按 <b>⟦Restart wall engine⟧</b>。'],
      ['墙面卡顿', '查看顶栏中的引擎帧率。大量 4K 视频流会占用很多显卡资源：小窗口请使用摄像机的第二路（较小的）码流。⟦System⟧ → <b>⟦🩺 Diagnose⟧</b> 会列出需要修复的问题。'],
      ['某块显示屏显示了墙面的错误部分', '调用 <b>⟦Display numbers⟧</b>。在 <b>⟦Displays⟧</b> 中调换输出或调换线缆，并在 Windows 中按与墙面相同的网格排列显示器。'],
      ['计划在错误的时间执行', '计划以控制器的时钟为准：在 <b>⟦System⟧</b> → <b>⟦Clock⟧</b> 中检查。'],
      ['本指南中的某个按钮不见了', '您的角色或权限不包含它。请询问管理员。'],
      ['忘记了密码', '如果您的账户有电子邮箱，在登录页面按 <b>⟦Forgot password?⟧</b>；否则由管理员在 <b>⟦Users and access⟧</b> 中设置新密码。'],
      ['技术支持要求提供诊断文件', '在 <b>⟦System⟧</b> → <b>⟦Diagnose and maintenance⟧</b> 中按 <b>⟦⬇ Download the diagnose file⟧</b> 并发送。文件中不包含密码。']] },
  { id: 'glossary', title: 'Wall Pro 中使用的术语', minutes: 2,
    lead: '本指南和控制台中使用的术语汇总。',
    glossary: [
      ['控制器', '连接显示屏并运行 Wall Pro 的电脑（例如 Hipersign V-Server）。'],
      ['控制台', '从任何电脑操作墙面的网页。'],
      ['墙面引擎', '控制器上解码信号源并绘制墙面的程序。'],
      ['显示屏', '墙面中的一块屏幕，由显卡的一个输出驱动。'],
      ['信号源', '墙上可以显示的任何内容：摄像机、电脑、采集输入、网页、文件。'],
      ['窗口', '放在墙上的信号源，有自己的大小、位置和设置。'],
      ['布局', '已保存的窗口排列，一键调用。'],
      ['网格', '窗口可吸附的均等单元，覆盖整面墙或各块显示屏。'],
      ['计划', '控制器在设定时间执行的操作，例如调用布局。'],
      ['布局轮巡', '依次显示多个布局。'],
      ['告警', '发生情况时切换墙面的规则。'],
      ['路由', '不移动任何内容即可更换窗口中的信号源。'],
      ['PTZ', '可以平移、俯仰和变焦的摄像机。'],
      ['ONVIF', 'IP 摄像机通用的标准，Wall Pro 借此找到它们。'],
      ['RTSP', '常见的摄像机流地址类型（rtsp://…）。'],
      ['VNC / RDP', '通过网络显示和控制另一台电脑屏幕的方式。'],
      ['拼缝补偿', '隐藏显示屏边框后面的那部分画面。'],
      ['EDID', '显示屏向显卡报告的自身信息。'],
      ['占用控制', '保留一面墙，使其他人无法更改。'],
      ['API 密钥', '中控系统发送命令时使用的密码。'],
      ['机器 ID', '用于许可证、标识一台控制器的代码。']] }
]}
];
