// Queue Pro 实时指南：简体中文文本。特殊括号中的英文按钮名由 tools/guide/make-content.py 根据 console/queue/i18n-queue.js 填写。
export const ZH = {
  title: '实时指南', voice: '语音', back: '用户指南',
  rooms: { counter: '在窗口', reception: '在前台', office: '经理办公室' },
  branch: '指南 · 诊所', dev: { kiosk: '指南 · 取号机', tv: '指南 · 候诊厅电视', display: '指南 · 1号窗口屏' },
  names: ['指南访客甲', '指南访客乙', '指南访客丙'], visitor: '指南 · 王丽', ticker: '欢迎！今天药房提供流感疫苗接种。',
  room: '候诊厅', counterWord: '窗口',
  views: { wide: '候诊厅', tv: '电视', kiosk: '取号机', counter: '1号窗口', desk: '在办公桌' },
  pick: '选择一节课', lessonN: '第 {n} 课', minutes: '{m} 分钟', start: '开始本课', again: '再做一次', next: '下一课', all: '所有课程',
  showMe: '演示给我看', letMe: '让我试试', repeat: '再说一遍', gotIt: '下一步', tryTip: '请操作：橙色框标出位置。如有困难，按“演示给我看”。',
  safe: '课程使用指南自己的练习分支（🧪 指南 · 诊所），访客和员工都是模拟的，并有它自己的取号机、电视和窗口屏。您的分支不受影响；“整理”会删除指南的分支和屏幕。请先以管理员身份登录控制台。',
  wellDone: '做得好！', tidy: '整理（删除指南的分支和屏幕）', tidied: '完成：已删除指南的练习分支及其取号机、电视和窗口屏。',
  sceneTag: '{room} · 取号机、电视和窗口屏实时更新',
  cert: '证书：已完成 {n}/{of} 课。', certGet: '🎓 领取证书', certName: '证书上显示的姓名', certMake: '生成证书', certPrint: '打印或保存为 PDF', certClose: '关闭',
  certTitle: '结业证书', certLine: '已完成全部 {n} 节课程：', certCourse: 'Hipersign Queue Pro 实时指南',
  certSkills: '叫号 · 服务 · 重新叫号与未到 · 暂挂 · 不按顺序叫号 · 前台取号 · 修改号票 · 预约 · 人数统计 · 搜索 · 开窗口 · 提问 · 电视滚动字幕 · 警报 · 智能排序 · 报表', certDate: '日期',
  gate: { title: '请先登录控制台', text: '实时指南在您自己的 Queue Pro 服务器上运行。请以管理员身份登录，然后再次打开实时指南（帮助 → 实时指南）。', errTitle: '无法开始本课', btn: '打开控制台' },
  lessons: {
    call: {
      title: '呼叫下一位访客', intro: '这是候诊厅。访客坐着等候并看电视。您在1号窗口工作：下方是 Queue Pro 的窗口页面。',
      steps: {
        next: { short: '下一位是谁', say: '页面显示您窗口的下一位访客及其等候时间。按下一步。', bubble: '下一位' },
        call: { short: '按“⟦Call next⟧”', say: '按“⟦Call next⟧”，或按 N 键。', bubble: '按“⟦Call next⟧”' },
        watch: { short: '看电视', say: '电视显示号码和去向，并大声播报。访客的手机也会响。' },
      },
      done: '“⟦Call next⟧”总是按智能排序规则呼叫 Queue Pro 排在第一位的访客。',
      quiz: { q: '按“⟦Call next⟧”时会发生什么？', a: ['电视显示并播报号码', '取号机打印号票', '窗口关闭'], yes: '正确。访客的手机也会响。', no: '不太对。电视会显示并播报号码。' },
    },
    serve: {
      title: '开始和结束', intro: '您已呼叫一位访客。访客坐下时按“⟦Start⟧”，结束时按“⟦Finish⟧”：这样才能统计等候和服务时间。',
      steps: {
        start: { short: '按“⟦Start⟧”', say: '访客已坐下。按“⟦Start⟧”。', bubble: '按“⟦Start⟧”' },
        finish: { short: '按“⟦Finish⟧”', say: '服务结束。按“⟦Finish⟧”。在流程中，“⟦Finish⟧”会把访客送到下一步。', bubble: '按“⟦Finish⟧”' },
      },
      done: '“⟦Finish and call next⟧”一次完成两步。快捷键：S 开始，F 结束。',
      quiz: { q: '为什么要按开始和结束？', a: ['统计等候和服务时间', '打印收据', '打开窗口'], yes: '正确。', no: '不太对。它们用于统计时间。' },
    },
    noshow: {
      title: '重新叫号，然后标记未到', intro: '您呼叫了访客，但没人来。重新叫号一次；仍未来，就标记为未到。',
      steps: {
        recall: { short: '按“⟦Call again⟧”', say: '按“⟦Call again⟧”，或按 R。', bubble: '按“⟦Call again⟧”' },
        watch: { short: '看电视', say: '电视再次呼叫该号码。' },
        noshow: { short: '按“⟦No-show⟧”', say: '仍然没人？按“⟦No-show⟧”，或按 X。', bubble: '按“⟦No-show⟧”' },
      },
      done: '如果访客后来到了，前台可以把他重新放回队列。',
      quiz: { q: '标记为未到的访客迟到了，谁能帮忙？', a: ['前台把他放回队列', '没人能帮', '只有管理员'], yes: '正确。', no: '不太对。前台可以把他放回队列。' },
    },
    hold: {
      title: '暂挂一位访客', intro: '访客需要去取一份文件。先暂挂他，服务其他人，等他回来再接着办理。',
      steps: {
        hold: { short: '按“⟦Put on hold⟧”', say: '按“⟦Put on hold⟧”。', bubble: '按“⟦Put on hold⟧”' },
        list: { short: '暂挂列表', say: '访客现在在“⟦On hold⟧”下，号码不变。按下一步。', bubble: '⟦On hold⟧' },
        back: { short: '按“⟦Call back⟧”', say: '他回来了。按“⟦Call back⟧”。', bubble: '按“⟦Call back⟧”' },
      },
      done: '暂挂的访客保留号码，不会失去位置。',
      quiz: { q: '暂挂会保留什么？', a: ['访客的号码', '窗口关闭状态', '什么都不保留'], yes: '正确。', no: '不太对。号码保持不变。' },
    },
    pick: {
      title: '不按顺序叫号', intro: '右侧列表中每位访客的位置都有原因。您可以不按顺序呼叫某位访客，比如您在服务台看到的人。',
      steps: {
        why: { short: '打开一位访客', say: '在“⟦Who comes next, and why⟧”下，打开第二位访客查看其分数。', bubble: '打开一位访客' },
        pick: { short: '按“⟦Call this one⟧”', say: '按“⟦Call this one⟧”。', bubble: '按“⟦Call this one⟧”' },
        watch: { short: '看电视', say: '电视呼叫这位访客的号码。' },
      },
      done: '分数说明了每位访客为何排在该位置，方便您向询问的人解释。',
      quiz: { q: '访客下方的分数说明什么？', a: ['他为何排在这个位置', '他的电话号码', '他付了多少钱'], yes: '正确。', no: '不太对。分数说明排位的原因。' },
    },
    add: {
      title: '在前台发号', intro: '有人无法使用取号机或手机。前台为他发一张号票，写上姓名和优先级。',
      steps: {
        open: { short: '按“⟦Add a visitor⟧”', say: '按“⟦Add a visitor⟧”。', bubble: '按“⟦Add a visitor⟧”' },
        name: { short: '输入姓名', say: '输入访客的姓名。', bubble: '输入姓名' },
        prio: { short: '选择优先级', say: '优先级选择“⟦Senior or pregnant⟧”。', bubble: '选择优先级' },
        give: { short: '按“⟦Give a ticket⟧”', say: '按“⟦Give a ticket⟧”。访客加入队列。', bubble: '按“⟦Give a ticket⟧”' },
      },
      done: '只有员工可以发 VIP 和紧急号票；取号机和手机不能选择。',
      quiz: { q: '谁可以发紧急号票？', a: ['只有员工', '取号机', '访客的手机'], yes: '正确。', no: '不太对。只有员工。' },
    },
    change: {
      title: '修改访客的号票', intro: '一位等候的访客需要无障碍服务。前台修改他的号票，不换新号码。',
      steps: {
        open: { short: '按“⟦Change⟧”', say: '在一位等候的访客上按“⟦Change⟧”。', bubble: '按“⟦Change⟧”' },
        prio: { short: '选择优先级', say: '优先级选择“⟦Accessible service⟧”。', bubble: '选择优先级' },
        save: { short: '按“⟦Save changes⟧”', say: '按“⟦Save changes⟧”。', bubble: '按“⟦Save changes⟧”' },
      },
      done: '同一窗口还可以把访客移到最前、换到其他服务，或移出队列。',
      quiz: { q: '修改优先级会换新号码吗？', a: ['不会，号码不变', '会，总是换', '只有 VIP 会换'], yes: '正确。', no: '不太对。号码不变。' },
    },
    checkin: {
      title: '预约签到', intro: '一位有预约的访客到了。为他签到：他以额外分数加入队列。',
      steps: {
        list: { short: '⟦Appointments arriving⟧', say: '右侧是今天的预约。按下一步。', bubble: '⟦Appointments arriving⟧' },
        chk: { short: '按“⟦Check in⟧”', say: '在第一个预约上按“⟦Check in⟧”。', bubble: '按“⟦Check in⟧”' },
      },
      done: '访客也可以在取号机上用四位数代码自行签到。',
      quiz: { q: '签到后的预约会得到什么？', a: ['队列中的额外分数', '一个免费窗口', '什么都没有'], yes: '正确。', no: '不太对。额外分数。' },
    },
    occupancy: {
      title: '统计室内人数', intro: 'Queue Pro 统计室内有多少人，并与允许的最多人数比较。员工可以手动修正。',
      steps: {
        plus: { short: '按 + 1', say: '一位访客没取号就进来了。按“+ 1”。', bubble: '按“+ 1”' },
        see: { short: '人数', say: '人数增加了。门口传感器也可以计数。按下一步。', bubble: '⟦People inside⟧' },
      },
      done: '室内允许的最多人数在“⟦Setup⟧”中设置。',
      quiz: { q: '还有什么可以统计室内人数？', a: ['门口传感器', '电视', '打印机'], yes: '正确。', no: '不太对。门口传感器。' },
    },
    search: {
      title: '查找访客', intro: '一位访客问还要等多久。找到他的号票。',
      steps: {
        type: { short: '输入号码', say: '在搜索框中输入他号码的开头。', bubble: '输入号码' },
        found: { short: '号票', say: '这是他的号票，包括服务和已等候时间。按下一步。', bubble: '已找到' },
      },
      done: '也可以按姓名或服务搜索。',
      quiz: { q: '可以按什么搜索？', a: ['号码、姓名或服务', '只能按号码', '只能按日期'], yes: '正确。', no: '不太对。号码、姓名或服务。' },
    },
    open: {
      title: '再开一个窗口', intro: '队列越来越长。再开一个窗口：它会立即开始叫号。',
      steps: {
        open: { short: '打开它', say: '在“⟦Counters⟧”下，打开关闭的窗口。', bubble: '打开窗口' },
        see: { short: '⟦Counters⟧', say: '窗口已开放。建议会提示您何时这样做。按下一步。', bubble: '⟦Counters⟧' },
      },
      done: '许可证按同时开放的窗口数计算。练习分支免费。',
      quiz: { q: '关闭的窗口会做什么？', a: ['不呼叫任何人', '只呼叫 VIP', '打印号票'], yes: '正确。', no: '不太对。它不呼叫任何人。' },
    },
    ask: {
      title: '询问您的队列', intro: '用您自己的话询问队列情况。答案来自您自己的数据；不会向外发送任何内容。',
      steps: {
        ask: { short: '选择一个问题', say: '按一个预设问题，例如“⟦Who has waited longest?⟧”。', bubble: '按一个问题' },
        answer: { short: '答案', say: '这就是答案。按下一步。', bubble: '答案' },
      },
      done: '您也可以在输入框中输入自己的问题。',
      quiz: { q: '答案来自哪里？', a: ['您自己的队列数据', '互联网', '另一个分支'], yes: '正确。', no: '不太对。来自您自己的数据。' },
    },
    ticker: {
      title: '电视上的滚动字幕', intro: '电视底部可以显示滚动字幕，每种语言一行：给等候的人看的消息。',
      steps: {
        text: { short: '输入字幕', say: '在“⟦Moving line at the bottom⟧”下，用您的语言输入一行。', bubble: '输入字幕' },
        save: { short: '按“⟦Save⟧”', say: '按“⟦Save⟧”。', bubble: '按“⟦Save⟧”' },
        watch: { short: '看电视', say: '字幕在电视底部滚动。' },
      },
      done: '电视用的图片和视频也在同一页面添加。',
      quiz: { q: '滚动字幕显示在哪里？', a: ['电视底部', '仅在取号机上', '访客的收据上'], yes: '正确。', no: '不太对。在电视底部。' },
    },
    alert: {
      title: '在所有电视上显示警报', intro: '出了状况。警报会同时在分支的所有电视和手机上显示消息。即使许可证已到期也能使用。',
      steps: {
        open: { short: '按“⟦Alert⟧”', say: '在顶部按“⟦Alert⟧”。', bubble: '按“⟦Alert⟧”' },
        pick: { short: '选择消息', say: '选择“⟦The system is paused for a few minutes. Please keep your ticket.⟧”。', bubble: '选择消息' },
        watch: { short: '看电视', say: '电视在所有内容之上显示警报。' },
        end: { short: '结束警报', say: '再按一次“⟦Alert⟧”结束警报。', bubble: '再按“⟦Alert⟧”' },
      },
      done: '还有“⟦Please leave the building calmly by the nearest exit.⟧”，或您自己的文字。',
      quiz: { q: '许可证到期后警报还能用吗？', a: ['能，安全第一', '不能', '仅工作日能用'], yes: '正确。', no: '不太对。它始终可用。' },
    },
    rules: {
      title: '修改智能排序规则', intro: '智能排序给每位等候的访客打分；分数最高者先办。修改 VIP 前移的幅度。',
      steps: {
        vip: { short: '拖动 ⟦VIP⟧ 滑块', say: '把“⟦VIP⟧”滑块向右拖到约 30 分。', bubble: '拖动“⟦VIP⟧”滑块' },
        order: { short: '当前顺序', say: '右侧的顺序立即改变。按下一步。', bubble: '⟦Order right now⟧' },
      },
      done: '“⟦Back to standard rules⟧”会把所有滑块复原。',
      quiz: { q: '智能排序中谁先办？', a: ['分数最高的访客', '最年轻的访客', '最后到的人'], yes: '正确。', no: '不太对。分数最高者。' },
    },
    reports: {
      title: '查看报表', intro: '报表显示等候、服务、员工和评分情况。',
      steps: {
        nav: { short: '打开“⟦Reports⟧”', say: '在菜单中打开“⟦Reports⟧”。', bubble: '打开“⟦Reports⟧”' },
        kpi: { short: '总计', say: '访客数、平均等候、平均服务、未到人数、评分和预测误差。按下一步。', bubble: '总计' },
        staff: { short: '员工', say: '每位员工：服务人数、服务时间和评分。按下一步。', bubble: '员工' },
      },
      done: '“⟦Export CSV⟧”把报表导出为电子表格文件。',
      quiz: { q: '如何把报表导出为电子表格？', a: ['⟦Export CSV⟧', '打印电视画面', '询问取号机'], yes: '正确。', no: '不太对。用“⟦Export CSV⟧”。' },
    },
  },
};
