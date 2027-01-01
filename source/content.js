// Hipersign Sign Pro user guide: the content. Each topic: id, title, lead, minutes, shots [{img, pins: [text per numbered mark], cap}], steps, tips, more.
window.GUIDE = [
{ group: 'Getting started', icon: '🚀', topics: [
  { id: 'welcome', title: 'Welcome to Sign Pro', minutes: 2, flow: true,
    lead: 'Sign Pro puts your pictures, videos, menus, offers and messages on any number of screens, from one place in your web browser. Nothing to install on your computer.',
    body: `<p>Every screen in your business (a menu board, a shop window, a reception TV) runs a small <b>player</b>. The player connects to your Sign Pro account and plays whatever you send it. If the internet drops, it keeps playing what it has stored.</p>
      <p>You work in five simple building blocks. You don't need all of them on day one: a picture and a screen are enough to start.</p>`,
    tips: [['💡', 'New here? Start with <a href="#quickstart">Your first screen in 10 minutes</a>. It walks you through everything once, in order.'], ['🧪', 'No screen at hand? Try everything on virtual screens with the <a href="#simulator">Simulator</a>.']] },
  { id: 'console', title: 'The console at a glance', minutes: 2,
    lead: 'The console is the web page where you run everything. It looks the same on every page, so you only learn it once.',
    shots: [{ img: 'console', cap: 'The Screens page, the first page you see after signing in.', pins: [
      '<b>Product switcher.</b> Shows the Hipersign product you are in (Sign Pro). If your company has other Hipersign products, you switch to them here.',
      '<b>? Help.</b> Ask a question in your own words. Also opens the user guide and the live guide.',
      '<b>Search.</b> Find any page, button, screen or playlist by typing. Shortcut: <kbd>Ctrl</kbd> + <kbd>K</kbd>.',
      '<b>Language.</b> English, العربية (Arabic) or 简体中文 (Chinese). Each person chooses their own.',
      '<b>Your account.</b> Your name and role. Opens Customise menu, User guide, Simulator (administrators), Classic look, Change password and Sign out.',
      '<b>Main menu.</b> The Sign Pro pages on top, Settings below. You only see the pages your role allows.',
      '<b>Alert…</b> The red button on every Sign Pro page. Puts an urgent message on your screens within seconds.'] }],
    tips: [['📘', 'Every page has a <b>Guide</b> link beside its title. It opens the chapter about that page. Many windows have <b>How this works</b>.'], ['💡', 'Prefer the older layout? Open your account menu and choose <b>Classic look</b>. Every feature is the same in both looks.']] },
  { id: 'quickstart', title: 'Your first screen in 10 minutes', minutes: 10, quick: true,
    lead: 'Five steps from an empty account to a screen playing your own content. Tick each step as you finish it.',
    steps: [
      ['Connect the screen', 'Start the player on the screen. It shows a <b>6-digit code</b>. In the console open <b>Screens</b> → <b>Add screen</b>, type the code and a name, then press <b>Add screen</b>.', 'add-screen', '#add-screen'],
      ['Upload your pictures or videos', 'Open <b>Media library</b> and press <b>Upload pictures, videos, PDFs or PowerPoint</b>, or simply drag files onto the page.', 'media', '#media'],
      ['Make a playlist', 'Open <b>Playlists</b> → <b>New playlist</b>. Give it a name, add your files with <b>+ From the media library</b>, set how many seconds each one shows, then <b>Save</b>.', 'playlist-editor', '#playlist-editor'],
      ['Choose what the screens play', 'Back on <b>Screens</b>, at the top: <b>When nothing is scheduled, every screen plays</b>. Pick your new playlist. Done: every screen plays it.', 'screens', '#screens'],
      ['Check it is playing', 'Each screen card shows a live picture and <b>Online</b>. Press <b>What\'s playing ›</b> on a card to see what it plays and why.', 'screen-card', '#screen-card']],
    tips: [['🎉', 'That is the whole basic loop. Everything else (schedules, layouts, kiosks, groups) builds on these same steps.']] }
]},
{ group: 'Screens', icon: '🖥', topics: [
  { id: 'screens', title: 'The Screens page', minutes: 3,
    lead: 'Every screen you own, what it shows right now, and what plays when nothing is scheduled.',
    shots: [{ img: 'screens', pins: [
      '<b>Online count.</b> How many screens are online now. Green: all of them. Amber: some. Red: none.',
      '<b>Default content.</b> What every screen plays when nothing is scheduled. Start here.',
      '<b>Groups.</b> Show only the screens of one group. <b>All</b> shows every screen.',
      '<b>＋ New group.</b> Make a display group and tick its screens. See <a href="#groups">Display groups</a>.',
      '<b>Screen card.</b> One per screen, with its live picture and status. See <a href="#screen-card">Reading a screen card</a>.',
      '<b>Add screen.</b> Connect a new screen with the code it shows.',
      '<b>Drag and drop.</b> Drag a playlist, layout or kiosk onto a screen, onto a group, or onto the top bar (every screen). A small menu asks what to do.'] }],
    more: `<h3>More buttons on this page</h3><ul class="feat">
      <li><b>Cards / List</b>: pictures for a few screens, a compact list for many.</li>
      <li><b>Live pictures (every 30 s)</b>: refreshes the pictures on the cards by itself.</li>
      <li><b>Play now…</b>: play something at once on every screen or some of them. See <a href="#play-now">Play now</a>.</li>
      <li><b>Screens in step…</b>: several screens playing exactly together, or one picture spread across them (a video wall made of separate TVs).</li>
      <li><b>USB stick…</b>: content on a USB stick, for screens with no network at all.</li>
      <li><b>On your phone</b>: run Screens, Play now, alerts and approvals from your phone.</li></ul>`,
    tips: [['💡', 'Tick screens in the List view to change many at once: Play now, what they play, time zone, add to or remove from a group, restart, update the app.']] },
  { id: 'add-screen', title: 'Add a screen', minutes: 4,
    lead: 'Connecting a screen takes about a minute: the screen shows a code, you type the code.',
    shots: [{ img: 'add-screen', pins: [
      '<b>Code shown on the screen.</b> Type the 6 digits the screen shows. A space in the middle is fine.',
      '<b>Name.</b> A name you will recognise, for example “Reception” or “Marina · Window”.',
      '<b>Groups (optional).</b> One or more group names, with commas between them. New names make new groups.',
      '<b>Screen mounted.</b> Landscape, or portrait turned clockwise or anticlockwise. The picture is turned for you.',
      '<b>Server address.</b> The address to type into the player app. With a tablet or phone, scan the QR code instead.',
      '<b>What is the screen?</b> Pick the kind of player and the box below shows its own steps.',
      '<b>Add screen.</b> Saves and connects the screen. Tick <b>Add another screen after this one</b> to add several in a row.'] }],
    steps: [
      ['Start the player on the screen', 'Use the player that fits the screen (see the list below). The first time, it shows a 6-digit code.'],
      ['Open Screens → Add screen', 'The <b>Add a screen</b> window opens.'],
      ['Type the code and a name', 'Add groups and the mounting if you like.'],
      ['Press Add screen', 'The screen shows its content within a few seconds and its card says <b>Online</b>.']],
    more: `<h3>Players you can use</h3><div class="plats">
      <div><b>HS-Media Box or another Android box</b><span>Install the Sign Pro player app, open it and type the server address. It starts by itself when the box powers on.</span></div>
      <div><b>Windows PC</b><span>Install the Windows player; it starts with Windows and plays full screen.</span></div>
      <div><b>Linux PC or Raspberry Pi</b><span>Install the Linux player package.</span></div>
      <div><b>Samsung professional display (Tizen)</b><span>Point the display's URL launcher to the server address.</span></div>
      <div><b>LG professional display (webOS)</b><span>Use the display's own web or app launcher with the server address.</span></div>
      <div><b>BrightSign player</b><span>Copy the BrightSign card files from the console to the SD card.</span></div>
      <div><b>Fire TV or Google TV stick</b><span>Install the player app on the stick.</span></div>
      <div><b>Smart TV or any browser</b><span>Open the server address in the browser, full screen.</span></div></div>
      <p class="small">The exact steps for each one are in the box under <b>What is the screen?</b> in the Add a screen window.</p>`,
    tips: [['⏱', 'A code lasts 30 minutes. If it has run out, the screen simply shows a new one.'], ['🔒', 'Each screen gets its own secret key when it is paired. Removing a screen in the console cuts it off at once.']] },
  { id: 'screen-card', title: 'Reading a screen card', minutes: 3,
    lead: 'Each card tells you, at a glance, whether a screen is fine and what it is doing.',
    shots: [{ img: 'screen-card', pins: [
      '<b>Live picture.</b> What the screen is showing now.',
      '<b>Status.</b> <b>Online</b>, <b>Offline</b>, or <b>Off hours</b> (outside the screen\'s on/off hours).',
      '<b>What it shows.</b> The file and the playlist or layout playing now.',
      '<b>What\'s playing ›</b> Opens the screen\'s plan: what plays, why it plays (a schedule entry, Play now, a default), and what comes next.',
      '<b>Groups.</b> The groups this screen is in.',
      '<b>Plays when nothing is scheduled.</b> This screen\'s own default. Leave it on <b>the default for all screens</b> to follow the setting at the top of the page.',
      '<b>Play now…</b> Play something on this screen at once.',
      '<b>⋯ More.</b> Every other action for this screen (see below).'] },
      { img: 'screen-more', cap: 'The ⋯ More menu of a screen.', pins: ['<b>⋯ More</b> menu.'] },
      { img: 'screen-settings', cap: '⋯ More → Settings: everything about one screen.', pins: [
      '<b>Groups.</b> With commas between them.',
      '<b>Screen mounted.</b> Landscape or portrait. The picture is turned only when the box gives a wide picture; a screen that is upright already stays as it is.',
      '<b>Time zone.</b> Its schedule, hours and daily restart follow it.',
      '<b>Screen hours.</b> Outside them the screen goes black. None = always on.',
      '<b>Sound.</b> The volume of this screen.',
      '<b>Bring the player back.</b> If the player app is closed, it starts again after this time.',
      '<b>Play in step with.</b> Screens with the same name here play together.',
      '<b>Video quality.</b> The original files, or lighter Full HD copies for a box that cannot keep up.',
      '<b>Save.</b>'] }],
    more: `<h3>What the ⋯ More menu does</h3><ul class="feat">
      <li><b>Screenshot</b>: asks the screen for a fresh picture of what it shows.</li>
      <li><b>Identify</b>: the screen shows its name for 10 seconds, so you know which one it is.</li>
      <li><b>Settings</b>: name, groups, mounting, time zone, on/off hours, volume, daily restart, video quality, notes.</li>
      <li><b>Restart player</b>: starts the player again (the box itself stays on).</li>
      <li><b>Log</b>: the player's recent messages, useful for support.</li>
      <li><b>Clean up storage</b>: removes files the screen no longer needs.</li>
      <li><b>Remove</b>: disconnects the screen from your account.</li></ul>
      <h3>Videos on this screen</h3><ul class="feat">
      <li><b>Downloading</b>: the card shows which file is on its way and how far it is. If the network is cut, the download goes on where it stopped.</li>
      <li><b>Slow network</b>: these videos stopped while playing, because the network was too slow.</li>
      <li><b>Not smooth on this box</b>: the video is too heavy for this box. Press <b>Video quality…</b> and choose <b>Lighter copies in Full HD</b>. Your original file is never changed, and it keeps playing until the lighter copy is ready.</li>
      <li><b>Video player on this screen</b>: some Android boxes with the newest player app offer the <b>Hipersign video player (trial)</b> in Settings. It uses the box's own video chip for videos that fill the screen. It is off until you choose it.</li></ul>` },
  { id: 'groups', title: 'Display groups', minutes: 3,
    lead: 'Groups let you treat many screens as one: “all menu boards”, “Marina branch”, “lobby screens”.',
    shots: [{ img: 'new-group', cap: 'Screens → ＋ New group', pins: [
      '<b>Group name.</b> For example “Kochi branch” or “Menu boards”.',
      '<b>Screens in it.</b> Tick the screens. Search the list, or use <b>Tick all shown</b> and <b>Untick all</b>.',
      '<b>What these screens play when nothing is scheduled (optional).</b> Leave it as it is, or give the whole group its own default.',
      '<b>Make group.</b> Creates the group. You can make an empty group now and put screens in it when you pair them.'] }],
    steps: [
      ['Open Screens and press ＋ New group', 'It is next to the group names above the list of screens.'],
      ['Name it and tick its screens', 'A screen can be in several groups.'],
      ['Press Make group', 'The group appears above the list. Click it to see only its screens.'],
      ['Use it', 'Choose the group in a schedule entry, an alert or Play now, or drag content onto the group\'s name to play it on all its screens.']],
    more: `<h3>Change or delete a group</h3><p>Click the group's name above the list, then <b>⚙ Group…</b>. There you can rename it (the new name is used everywhere: its screens, schedules, alerts, ads and users), change its screens, or <b>Delete group</b>. Deleting keeps the screens; they just leave the group.</p>
      <p>Other ways: type group names in <b>Add a screen</b> or in a screen's <b>Settings</b>, or tick screens in the List view and use <b>Add to group…</b>.</p>`,
    tips: [['🛡', 'A group that a schedule or alert still uses cannot be deleted, so nothing falls back to every screen by mistake. Change those first.'], ['👥', 'You can give a person only some groups (a branch manager). They then see and control only those screens. See <a href="#users">Users and access</a>.']] },
  { id: 'play-now', title: 'Play now', minutes: 2,
    lead: 'Put something on screens immediately, over the schedule, for as long as you choose. Then the schedule carries on by itself.',
    shots: [{ img: 'play-now', pins: [
      '<b>Play.</b> Choose a layout or playlist.',
      '<b>For.</b> How long: for example 1 hour or 4 hours.',
      '<b>Screens.</b> Every screen, or the screens and groups you choose.',
      '<b>Play now.</b> Starts at once.'] }],
    steps: [['Press Play now…', 'On the Screens page (all screens) or on one screen\'s card.'], ['Choose what and for how long', ''], ['Press Play now', 'The strip at the top of the Screens page shows what is playing now, with a <b>Stop</b> button.']],
    tips: [['💡', 'A new Play now on the same screens replaces the earlier one. <b>Undo</b> brings the earlier one back.'], ['🖱', 'Quicker: drag a playlist from the Drag and drop panel onto a screen or a group and choose Play now.']] },
  { id: 'emergency', title: 'Emergency alert (Alert…)', minutes: 2,
    lead: 'The red Alert… button puts a message over everything on the chosen screens within 5 seconds, until you clear it.',
    shots: [{ img: 'emergency', pins: [
      '<b>Message.</b> Type it, or press one of the ready messages above (Fire alarm, Evacuate now, Fire drill in progress…).',
      '<b>Kind.</b> Emergency (red, blinking), Warning (amber) or Notice (blue). Next to it: the whole screen or a band.',
      '<b>Send alert.</b> Goes out at once.'] }],
    steps: [['Press Alert… (red, top right of any Sign Pro page)', ''], ['Choose a ready message or type your own', ''], ['Choose the kind, where on the screen, and which screens', 'Set <b>Take it down after</b> minutes, or 0 to keep it until you clear it.'], ['Press Send alert', 'To end it, press <b>Clear</b> on the alert shown on the Screens page.']],
    tips: [['⚠', 'Do not confuse it with the <b>Alerts</b> page in the menu. That page is about telling you when a screen goes offline or runs hot. See <a href="#alerts">Screen alerts</a>.'], ['📡', '<b>Automatic alerts from official feeds (CAP)</b> can show government warnings (weather, civil defence) by themselves.']] }
]},
{ group: 'Content', icon: '🎨', topics: [
  { id: 'media', title: 'Media library', minutes: 3,
    lead: 'All your pictures, videos, PDFs and PowerPoint files, in folders, ready to use in playlists.',
    shots: [{ img: 'media', pins: [
      '<b>Upload pictures, videos, PDFs or PowerPoint.</b> Several files at once.',
      '<b>✨ AI picture.</b> Make a picture from a sentence (when your account has the AI picture service).',
      '<b>Drop zone.</b> Or simply drag files from your computer onto the page.',
      '<b>Search and filters.</b> By name, folder or tag; pictures, videos or PDFs only.',
      '<b>Folders.</b> Click one to open it.',
      '<b>New folder.</b> Also: drop files on it to upload into it.'] },
      { img: 'media-folder', cap: 'Inside a folder: each file shows where it is used, its tags, Edit and Delete.', pins: [] }],
    more: `<ul class="feat"><li><b>Tags</b> (for example “winter”, “breakfast”) help you find files and let reports group an advertiser's files.</li>
      <li><b>Expiry date</b>: a file stops playing by itself after its last day, perfect for offers.</li>
      <li>The summary line shows how many files are <b>not used anywhere</b>, so you can tidy up.</li>
      <li>PowerPoint and PDF files become one slide per page.</li>
      <li><b>Heavy for small players</b>: this video is larger than 4K or has a very high data rate. It may stutter on a small box. <b>Lighter copy ready</b> means a Full HD copy exists for the screens set to lighter copies. See <a href="#screen-card">Reading a screen card</a>.</li></ul>` },
  { id: 'playlists', title: 'Playlists', minutes: 2,
    lead: 'A playlist is a list of things to show in turn: pictures, videos, web pages, designed slides and widgets.',
    shots: [{ img: 'playlists', pins: [
      '<b>New playlist.</b> Starts an empty playlist.',
      '<b>All / In use / Not used.</b> Filter the cards. There is also a search box and a sort order.',
      '<b>A playlist card.</b> Its first picture, how many items and how long, and where it is used (“In use”).',
      '<b>Edit.</b> Next to it: <b>Play now</b>, and under <b>⋯ More</b>: Preview, Copy, Delete.',
      '<b>Brand kit.</b> Your logo, colours and font, used by every designed slide.'] }] },
  { id: 'playlist-editor', title: 'Building a playlist', minutes: 4,
    lead: 'Add items, put them in order, choose how long each one shows. Save.',
    shots: [{ img: 'playlist-editor', pins: [
      '<b>Name.</b> Tick <b>Shuffle</b> to play in random order.',
      '<b>⋮⋮ Drag to reorder.</b> Or use the ↑ ↓ arrows.',
      '<b>Seconds.</b> How long this item shows. Videos play to the end.',
      '<b>Transition.</b> Fade and others. Next to it: how the picture fits the screen.',
      '<b>📅 Always.</b> Limit an item to some days, hours or dates. <b>⚡ Rule…</b> plays it only when a condition is true.',
      '<b>✕</b> Removes the item.',
      '<b>Add content.</b> Upload files, Design a slide, + Widget, + From the media library, + Text slide, + Web page, + Canva design, 📢 Ad break, 🔴 Live input, + Another playlist.',
      '<b>Save.</b> Or <b>Save and preview</b> to see it play.'] }],
    steps: [['Open Playlists → New playlist (or Edit)', ''], ['Add items with the buttons at the bottom', 'Or drag items from the Drag and drop strip into the list.'], ['Order them and set the seconds', '<b>Every picture and slide: [10] s → Apply</b> sets them all at once.'], ['Press Save', 'Screens that play this playlist change within about 30 seconds.']],
    tips: [['📷', '<b>Proof photo</b> asks the screen to take a picture each time the item plays, as proof for advertisers.']] },
  { id: 'designer', title: 'Design a slide', minutes: 3,
    lead: 'Make good-looking slides in the console: start from a ready-made design and change the words.',
    shots: [{ img: 'designer', cap: 'Design a slide: choose a starting point.', pins: [] }, { img: 'designer-edit', cap: 'The slide editor: click a text to change it, drag to move.', pins: [] }],
    steps: [['In a playlist, press ✎ Design a slide', ''], ['Pick a ready-made slide', 'Filter by type of business (retail, restaurant, office, hospital…) and language. They use your Brand kit colours and font.'], ['Click any text to change it', 'Drag things to move them; the panel on the right changes colours, sizes and pictures.'], ['Press Done', 'The slide is added to the playlist.']],
    tips: [['✍', '<b>Write my slide</b>: describe the slide in a sentence and it is written for you (when the AI writer is available on your account).']] },
  { id: 'widgets', title: 'Widgets', minutes: 2,
    lead: 'Live information that updates by itself: clock, weather, news, countdowns, calendars, social posts and more.',
    shots: [{ img: 'widgets', cap: 'In a playlist: + Widget', pins: [] }],
    more: `<div class="chips">${['Clock and date', 'Countdown', 'Weather', 'News feed', 'Table from Google Sheets', 'YouTube video', 'QR code', 'Now serving (token numbers)', 'Business dashboard (Power BI, Looker, Grafana, Tableau)', 'Scrolling ticker', 'Prayer times', 'Date in several calendars', 'Currency and gold rates', 'Calendar events', 'Meeting rooms', 'Google Slides or PowerPoint', 'Social media posts', 'Birthdays and welcomes', 'Menu board', 'World clocks', 'Days without an accident', 'Notice board', "Today's schedule", 'Weather forecast'].map(x => '<span>' + x + '</span>').join('')}</div>` },
  { id: 'layouts', title: 'Layouts', minutes: 3,
    lead: 'A layout divides a screen into parts: for example a main picture, a ticker at the bottom and a clock at the side.',
    shots: [{ img: 'layouts', pins: ['<b>New layout.</b> Choose a starting point.', '<b>A layout card.</b> Its parts and where it is used.'] },
      { img: 'layout-new', cap: 'New layout: choose a starting point.', pins: [] },
      { img: 'layout-editor', cap: 'Editing a layout: each part plays a playlist, a scrolling text, a clock or a text.', pins: [] }],
    steps: [['Layouts → New layout', 'Pick a shape: Full screen, Main with a ticker, L-bar, Four quarters, Menu board in three columns, portrait shapes…'], ['Click a part', 'Choose what it plays: a playlist, a scrolling text, a clock or a text. Or drag a playlist onto a part.'], ['Adjust if you like', 'Drag a part to move it, drag its corner to resize. Positions are in percent, so the layout fits any screen of that shape.'], ['Save', 'Then choose the layout as a screen\'s default, in a schedule entry, or with Play now.']] },
  { id: 'kiosks', title: 'Touch kiosks', minutes: 4,
    lead: 'Touch screens with big buttons: menus, directories, product catalogues. A button opens another page of buttons, an information card, a playlist, a picture or a web page. The kiosk goes back to the start when nobody touches it.',
    shots: [{ img: 'kiosks', pins: ['<b>New kiosk.</b> Start blank or from a ready-made kiosk.', '<b>A kiosk card.</b> Its buttons, its other pages, and where it is used.', '<b>Try it.</b> Opens the kiosk to test it with your mouse.'] },
      { img: 'kiosk-new', cap: 'New kiosk: start blank, or from a ready-made kiosk for a real place (restaurant, mall, hotel, hospital, showroom).', pins: [] },
      { img: 'kiosk-editor', cap: 'Editing a kiosk: design on the left, live preview on the right. Touch a button in the preview to open its page or card.', pins: [] }],
    steps: [['Touch kiosks → New kiosk', 'Pick a ready-made kiosk to have a complete demo at once, then change the names, prices and links to your own. Or start blank.'], ['Add buttons', 'Each opens another page of buttons, an information card (text, picture, price, where it is, a QR code to scan with a phone), a playlist, a picture, a video or a web page.'], ['Add more pages', 'In the Buttons tab press <b>＋ New page</b>, or choose <b>＋ A new page of buttons</b> in a button’s “Opens…”. Visitors move with <b>Back</b> and <b>Home</b>.'], ['Choose a look', 'Ready-made looks, button style and shape, columns, colours, your logo, landscape or portrait.'], ['Set when it goes back to the start', 'After a number of seconds without a touch. It first asks “Still there?” with a 10-second countdown.'], ['Save, then put it on a touch screen', 'As the screen\'s default, in a schedule, or with Play now.']],
    tips: [['♿', 'On a tall (portrait) screen, tick <b>buttons in the lower half</b> so children and wheelchair users can reach them.'], ['📊', 'Every touch of a button is counted in Reports, so you can see what visitors look for most.'], ['🌐', 'Two languages: choose “English and العربية” when you start from a demo, or set a kiosk’s language and add a language button that opens the other kiosk. Nobody touching it: back to the first language.'], ['🔍', 'Big directories: tick <b>Search on the home page</b>. Visitors type on a keyboard drawn on the screen and find any shop, dish or doctor, on any page.']] }
]},
{ group: 'Scheduling', icon: '📅', topics: [
  { id: 'schedule', title: 'Schedule', minutes: 4,
    lead: 'What plays on which screens, on which days and at which hours. Everything else is automatic.',
    shots: [{ img: 'schedule', pins: [
      '<b>Week, Month or List.</b>', '<b>Today, ‹ ›.</b> Move through the dates.', '<b>Show for.</b> Every screen, or the plan of one screen or group.', '<b>An entry.</b> Click it to change it.', '<b>Schedule content.</b> Adds an entry.', '<b>Drag and drop.</b> Drag a playlist onto a day and hour to schedule it there.'] },
      { img: 'schedule-entry', cap: 'Schedule content', pins: [] }],
    steps: [['Press Schedule content', ''], ['Choose what plays', 'A layout or playlist, and a name if you like.'], ['Choose where', '<b>Every screen</b>, or <b>Chosen screens and groups</b>.'], ['Choose when', 'Days (none ticked = every day), From and To times, first and last day. Quick buttons: Breakfast, Lunch, Evening, Weekdays, Weekend…'], ['Set the priority and Save', 'Higher wins when two entries overlap.']],
    more: `<h3>What a screen plays, in order</h3><ol class="order">
      <li><b>An emergency alert</b> (Alert…), over everything.</li>
      <li><b>Play now</b>, for its time.</li>
      <li><b>Schedule entries</b> that are on now, the highest priority first.</li>
      <li><b>The screen's own default</b> (on its card).</li>
      <li><b>The default for all screens</b> (top of the Screens page).</li></ol>
      <p>Not sure why a screen shows something? Press <b>What's playing ›</b> on its card: it says which of these it is.</p>` }
]},
{ group: 'Results and business', icon: '📈', topics: [
  { id: 'reports', title: 'Reports (proof of play)', minutes: 2,
    lead: 'What played, where, how often and for how long, and how much of the time each screen was online.',
    shots: [{ img: 'reports', pins: ['<b>Dates.</b> Today, last 7, 30 or 90 days, or your own dates.', '<b>Filters.</b> All screens or some, a content name, a campaign.', '<b>Figures.</b> Plays, time on screen, screens that played it, screens online, proof photos.'] }],
    more: `<ul class="feat"><li>The first line sums it up in words: what played most and the busiest screen.</li><li><b>CSV</b> and <b>Print / save as PDF</b> for your records or your advertisers.</li><li><b>Weekly email</b> sends the report by itself every week.</li><li><b>By hour of the day</b> shows when content plays most.</li></ul>` },
  { id: 'alerts', title: 'Screen alerts', minutes: 2,
    lead: 'Get an email or WhatsApp message when a screen goes offline, fills up or runs hot, before customers notice.',
    shots: [{ img: 'alerts', pins: ['<b>Tell the people below when a screen needs attention.</b> Tick to turn alerts on.', '<b>Limits.</b> Offline for more than N minutes, storage below N MB, hotter than N °C. Optionally also when it is back online.', '<b>Who hears about it.</b> Name, email, WhatsApp number and, for branch managers, only their screen groups.', '<b>WhatsApp gateway.</b> The send address from your WhatsApp provider.'] }],
    tips: [['✉', 'Emails need a mail server, set under System → Alerts. Hipersign sets this up for cloud accounts.']] },
  { id: 'approvals', title: 'Approvals', minutes: 2,
    lead: 'If you want a second pair of eyes: what editors publish waits until an approver says yes.',
    shots: [{ img: 'approvals', pins: ['<b>What editors publish waits for approval.</b> Tick to turn it on.', '<b>Waiting.</b> Changes waiting for a decision, with Approve or Reject.'] }],
    more: `<p>With this on, schedule entries, Play now, what screens play when nothing is scheduled, and changes to playlists and layouts that are on screens wait until an administrator or an approver approves them. New playlists and layouts, drafts and emergency alerts never wait.</p><p>Make someone an approver in <a href="#users">Users and access</a>: tick <b>May approve what others publish</b>.</p>` },
  { id: 'ads', title: 'Ad sales', minutes: 3,
    lead: 'Sell space on your screens: advertisers, campaigns booked into ad breaks, the price card, proof of play and invoices.',
    shots: [{ img: 'ads', pins: ['<b>Figures.</b> On air now, waiting for approval, booked, advertisers.', '<b>Tabs.</b> Campaigns, Booking calendar, Advertisers, Invoices, Ad break and prices.', '<b>Book a campaign.</b> Advertiser, files, slots, dates and screens; the price is worked out for you.', '<b>A campaign.</b> Its days, slots, screens, price and status, with Proof of play, Send report and Invoice.'] }],
    steps: [['Put a 📢 Ad break in the playlists that carry adverts', 'Each break has a number of slots.'], ['Add an advertiser', ''], ['Book a campaign', 'The booking calendar shows which screens and days still have free slots.'], ['After the campaign', 'Send the proof-of-play report and the invoice from the campaign\'s row.']] }
]},
{ group: 'Settings', icon: '⚙', topics: [
  { id: 'users', title: 'Users and access', minutes: 3,
    lead: 'Who can sign in, and what each person may do.',
    shots: [{ img: 'users', pins: ['<b>Add user.</b>', '<b>People.</b> Name, sign-in, role, access, last sign-in, status. Edit or Delete.', '<b>Menus for roles.</b> Which pages each role sees, and in which order.', '<b>Sign-in.</b> Two-step sign-in for everyone, a company directory, single sign-on, password rules.'] },
      { img: 'add-user', cap: 'Add user', pins: [] }],
    more: `<h3>Roles</h3><div class="roles"><div><b>Operator</b><span>Watches the screens, reports and logs, and can send an emergency alert. Cannot change content.</span></div><div><b>Editor</b><span>Makes and changes content: media, playlists, layouts, kiosks, the schedule, Play now and the screens.</span></div><div><b>Administrator</b><span>Everything, including users and settings.</span></div></div>
      <p><b>Sign Pro screens</b>: leave empty for every screen, or type groups to make a branch manager who sees only those screens. <b>May approve what others publish</b> makes the person an approver.</p>`,
    tips: [['🔐', 'Everyone can change their own password from the account menu. <b>Set up my two-step sign-in</b> adds a code from a phone app.']] },
  { id: 'licence', title: 'Licence and features', minutes: 1,
    lead: 'What your licence includes, what is extra, and how long a trial has left.',
    shots: [{ img: 'licence', pins: ['<b>Your licence.</b> Customer, Machine ID, licence key, supplier.', '<b>Request a quote</b> for anything not included.', '<b>Print / PDF</b> for your records.'] }],
    more: `<h3>Standard, Plus and Enterprise</h3><ul class="feat">
      <li><b>Every edition</b>: playlists, layouts, schedules, widgets, emergency alerts, and playing on without a network.</li>
      <li><b>From Plus</b>: touch kiosks, screens in step and video walls, proof of play (Reports), approval before publishing.</li>
      <li><b>Enterprise</b>: ad sales, single sign-on, API and webhooks.</li></ul>
      <p>A trial has everything. A licence sold before the editions were divided like this keeps every feature. This page always shows what your own licence includes.</p>` },
  { id: 'eventlog', title: 'Event log', minutes: 1,
    lead: 'Every change, by people, schedules, control systems and the system itself. The answer to “who changed this, and when?”',
    shots: [{ img: 'eventlog', pins: ['<b>Search</b> for a name or a word.', '<b>Category</b> narrows the list.', '<b>Download CSV</b> keeps a copy.'] }] },
  { id: 'system', title: 'System', minutes: 2,
    lead: 'The whole installation: updates, default language, licence, clock, and checks.',
    shots: [{ img: 'system', pins: ['<b>Things to look at.</b> Diagnose checks the system and lists anything to look at, with an Open button for each.', '<b>Language.</b> The default language for new users and for the screens\' welcome pages.', '<b>Licence.</b> Trial days, Machine ID, and the products on this account.'] }],
    tips: [['☁', 'On Sign Pro Cloud, Hipersign keeps your account up to date: new versions arrive by themselves, and your screens get their new player app from here.']] },
  { id: 'api', title: 'API and control', minutes: 1,
    lead: 'For control panels and your own software. Most users never need this page.',
    shots: [{ img: 'api', cap: 'The command console and ready examples. (The API key is hidden in this picture.)', pins: [] }],
    tips: [['🔑', 'Keep your API key private: it gives full control. Webhooks tell other systems (your ERP, help desk, Teams, Slack) when something happens.']] },
  { id: 'simulator', title: 'Try everything with the Simulator', minutes: 3,
    lead: 'See your content play with no screens or players: virtual screens run in your browser. Good for a demo, for training, and for trying a change before it goes to real screens.',
    shots: [{ img: 'simulator', cap: 'The Simulator with four virtual screens: a TV, a portrait totem, a touch kiosk and a menu board.', pins: [] }],
    body: `<p>Administrators open it from the account menu: <b>🧪 Simulator</b>. It opens in a new tab.</p>
      <ul><li><b>Add a virtual screen</b>: a TV, a portrait totem, a touch kiosk or a menu board. It is connected at once, with no code to type.</li>
      <li><b>Use it like a real screen</b>: it appears on the Screens page in the group “Simulator” and plays what you send: schedules, Play now, alerts, kiosks and groups. Use the mouse as a finger on a touch kiosk.</li>
      <li><b>↻ Turn</b> switches portrait and landscape. <b>Full size</b> shows the screen large. <b>Off</b> shows what happens when a screen is switched off.</li>
      <li><b>⇆ Console beside</b> shows the console next to the virtual screens, so you see each change happen.</li></ul>
      <p>If your licence has other Hipersign products, the Simulator has a tab for each of them too.</p>`,
    tips: [['🧪', 'Everything the Simulator makes is marked 🧪 and does not use your licence. <b>Remove everything the simulator made</b> removes only those things.'], ['⚠', 'A change for <b>every screen</b> also reaches your real screens. To try something safely, choose the group “Simulator”.']] },
  { id: 'help', title: 'Help, search and your account', minutes: 2,
    lead: 'Three helpers that are always at the top of the page.',
    shots: [{ img: 'help', cap: '? Help: the user guide, the live guide, and questions in your own words.', pins: [] }, { img: 'search', cap: 'Search (Ctrl K): type what you want to do, press Enter. It also finds chapters of the guide.', pins: [] }, { img: 'account', cap: 'Your account menu.', pins: [] }],
    more: `<h3>Ways to learn</h3><ul class="feat">
      <li><b>📘 Sign Pro user guide</b>: this guide, inside the console. Also as a PDF, in A4 or Letter.</li>
      <li><b>🎬 Live guide</b>: learn by doing. Short lessons beside the real console, in a 3D hotel, restaurant, shop and office, with a voice and a certificate at the end. Sign in as an administrator. The lessons use their own virtual screens, never your real ones.</li>
      <li><b>Videos</b>: on the first page of the user guide, under <b>Watch the videos</b>. They need the internet.</li></ul>
      <p>The guide, the live guide and the videos are in English, Arabic and Chinese.</p>` }
]},
{ group: 'Reference', icon: '📚', topics: [
  { id: 'troubleshooting', title: 'Troubleshooting', minutes: 3, lead: 'The questions new users ask most, with the answer and where to click.', faq: [
    ['A screen says Offline', 'Check the screen has power and network. On the card, <b>Last seen</b> tells you when it last checked in. Restart the box if it stays offline for more than a few minutes. The screen keeps playing what it has stored while it is offline.'],
    ['A screen shows the wrong thing', 'Press <b>What\'s playing ›</b> on its card. It tells you whether an alert, a Play now, a schedule entry or a default is the reason. Stop the Play now or change the entry.'],
    ['I changed a playlist but the screen did not change', 'Screens pick up changes within about 30 seconds. If Approvals is on, the change may be waiting for an approver (Approvals page).'],
    ['The code on the screen is not accepted', 'Codes last 30 minutes; the screen shows a new one when it runs out. Type the 6 digits exactly as shown.'],
    ['A video does not play', 'Use MP4 (H.264) where you can. Very large or unusual files can be too heavy for small boxes. Check the screen\'s <b>Log</b> under ⋯ More.'],
    ['A video stops and starts, or is not smooth', 'Look at the screen\'s card. <b>Slow network</b>: wait until the video is stored on the box, and check the network. <b>Not smooth on this box</b>: open ⋯ More → <b>Settings</b> → <b>Video quality on this screen</b> and choose <b>Lighter copies in Full HD</b>.'],
    ['A screen\'s storage is full', '⋯ More → <b>Clean up storage</b> removes files it no longer needs. Remove unused files from the Media library too.'],
    ['Two schedule entries overlap', 'The one with the higher priority plays; with equal priority, the newest. Use <b>Show for</b> on the Schedule page to see one screen\'s plan.'],
    ['I cannot see a page in the menu', 'Your role or your licence does not include it. Ask your administrator.'],
    ['A message says “in Sign Pro Plus and Enterprise” or “in Sign Pro Enterprise”', 'Your edition does not have this feature. What you made before keeps playing. See <a href="#licence">Licence and features</a>, or ask your supplier about an upgrade.'],
    ['I need help from Hipersign', 'Use <b>? Help</b> first. For support, System → Diagnose → download the diagnose file and send it to Hipersign support. Passwords and keys are always left out.']] },
  { id: 'glossary', title: 'Words used in Sign Pro', minutes: 2, lead: 'Every word you meet in the console, in one line each.', glossary: [
    ['Screen (player)', 'A display with a player, connected to your account.'], ['Pairing code', 'The 6-digit code a new screen shows, typed in Add a screen.'], ['Display group', 'A named set of screens you can target together.'],
    ['Media', 'Your pictures, videos, PDFs and PowerPoint files.'], ['Playlist', 'Items shown one after the other.'], ['Item', 'One thing in a playlist: a picture, a video, a slide, a web page, a widget.'],
    ['Layout', 'A screen divided into parts, each playing something.'], ['Zone (part)', 'One area of a layout.'], ['Touch kiosk', 'A touch screen with buttons that open content.'],
    ['Default', 'What plays when nothing is scheduled, for all screens or one screen.'], ['Schedule entry', 'Content set to play on some screens at some times.'], ['Priority', 'Which entry wins when two overlap: higher wins.'],
    ['Play now', 'Content played at once, over the schedule, for a set time.'], ['Emergency alert', 'A message shown over everything, from the red Alert… button.'], ['Screen alerts', 'Messages to you when a screen goes offline, fills up or runs hot.'],
    ['Proof of play', 'The record of what played where and when (Reports).'], ['Ad break', 'A playlist item with slots that advertisers\' campaigns fill.'], ['Brand kit', 'Your logo, colours and font for designed slides.'],
    ['Information card', 'A kiosk page with a text, a picture, a price or a QR code.'], ['Lighter copy', 'A Full HD copy of a video, for a box that cannot play the original smoothly.'], ['Simulator', 'Virtual screens in your browser, to try things without hardware.'], ['Widget', 'A live item such as a clock, weather or news.'], ['Approver', 'A person who may approve what editors publish.'], ['Sign Pro Cloud', 'Sign Pro run by Hipersign for you, in the cloud.']] }
]}];
