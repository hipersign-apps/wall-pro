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
      <p><b>双击</b>窗口可铺满它所覆盖的网格单元（已设置网格时），再双击铺满所在显示屏，再双击铺满整面墙。按住 <b>Shift</b> 或 <b>Ctrl</b> 点击，或在空白墙面上拖动，可以选中多个窗口；此时面板提供对齐、相同大小和组合。</p>`,
    tips: [['💡', '完整的快捷键列表始终位于布局设置底部的 <b>⟦Shortcuts⟧</b> 中。']] },
  { id: 'window-settings', title: '窗口设置：画面、标签、边框、声音', minutes: 4,
    lead: '每个窗口都有自己的设置。它们只改变此布局中的这个窗口，信号源本身保持不变。',
    shots: [{ img: 'window-settings', cap: '窗口的设置（从外观往下）。', pins: [
      '<b>⟦Appearance⟧。</b>画面形状（拉伸、加黑边适应或裁剪填充）、旋转、左右镜像、上下翻转和不透明度。',
      '<b>⟦Picture⟧。</b>亮度、对比度、饱和度、色温、锐度等。',
      '<b>⟦Label⟧。</b>在窗口一角显示信号源名称或您自己的文字。',
      '<b>⟦Border⟧。</b>彩色边框及其宽度。<b>⟦Flash the border (alarm)⟧</b> 可引起注意，例如告警时。',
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
    tips: [['🚨', '告警可以自动显示紧急消息，例如火警面板调用 Wall Pro 时。请参阅 <b>⟦Alarms⟧</b>。']] }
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
    tips: [['🎯', '大多数窗口用 1080p 视频流就足够了。4K 视频流请留给横跨多块显示屏的窗口：它们占用的显卡资源要多得多。']] }
]}
];
