// Hipersign Wall Pro user guide: the content (English). The same format as the Sign Pro guide (../content.js): each topic has
// id, title, lead, minutes, shots [{img, pins: [text per numbered mark], cap}], steps, tips, faq, more.
// The pictures come from tools/guide/wall/capture_all.py; each shot's pins follow the order of its marks there.
window.GUIDE = [
{ group: 'Getting started', icon: '🚀', topics: [
  { id: 'welcome', title: 'Welcome to Wall Pro', minutes: 2, flow: true,
    lead: 'Wall Pro runs your video wall from a web browser: cameras, PCs, capture inputs, web pages and files, on any number of displays, arranged the way you want and changed in one click.',
    body: `<p>The <b>controller</b> (a Hipersign V-Server or another PC running Wall Pro) is connected to the displays of the wall. It decodes every camera and input and draws one big picture across all the displays. You run it from the <b>console</b>, a web page, so nothing is installed on your own PC.</p>
      <p>You work with five building blocks. On your first day you only need the first three: add your sources, drag them onto the wall, save the arrangement as a layout.</p>`,
    tips: [['💡', 'New here? Start with <a href="#quickstart">Your first wall in 10 minutes</a>. It walks you through everything once, in order.'],
      ['🧪', 'No wall connected yet? An administrator can open the <b>Simulator</b> from the account menu: it draws a virtual wall in a browser tab, with demo cameras and PCs, so you can practise everything in this guide.']] },
  { id: 'quickstart', title: 'Your first wall in 10 minutes', minutes: 10, quick: true,
    lead: 'Five steps from a new controller to a saved layout on the wall. Tick each step as you finish it.',
    steps: [
      ['Sign in', 'Open the controller\'s address in Chrome or Edge, sign in, and choose your own password the first time.', 'signin', '#signin'],
      ['Add your cameras and PCs', 'Open <b>Sources</b> → <b>Find cameras</b> to add cameras from the network, or <b>Add source</b> for a stream, a PC, a web page or a file. Capture inputs appear by themselves.', 'sources', '#sources'],
      ['Put them on the wall', 'Open <b>Wall control</b> and drag sources from the list onto the wall, or press <b>+</b> beside a source. Use <b>Quick layouts</b> to arrange them in one click.', 'wall', '#place'],
      ['Save the layout', 'Press <b>Save as…</b>, give the arrangement a name such as “Day shift”, and press <b>Save</b>. It becomes a tab above the wall.', 'save-as', '#layouts'],
      ['Recall it any time', 'Click the layout\'s tab, or press <b>Recall to wall</b> on <b>Layouts &amp; schedules</b>. The wall changes in one step, with a short fade.', 'layouts', '#layouts']],
    tips: [['🎉', 'That is the whole basic loop. Schedules, alarms, recordings and routing all build on sources and layouts.']] },
  { id: 'console', title: 'The console at a glance', minutes: 3,
    lead: 'The console is the web page where you run the wall. Every page has the same top bar and menu, so you only learn it once.',
    shots: [{ img: 'console', cap: 'The console with the Wall control page open, where operators spend most of their time.', pins: [
      '<b>Product switcher.</b> Shows the Hipersign product you are in (Wall Pro). If the controller also runs Meet Pro, Book Pro or Sign Pro, you switch to them here. The version number is beside it.',
      '<b>Status.</b> The wall engine\'s frame rate, how many capture inputs have a signal, and how the engine draws the wall. Green is good, amber needs a look. Alarms, messages on the wall and running recordings also show here.',
      '<b>? Help.</b> Ask a question in your own words, or open this guide.',
      '<b>Search.</b> Find any page, button, source or layout by typing. Shortcut: <kbd>Ctrl</kbd> + <kbd>K</kbd>.',
      '<b>Language.</b> English, العربية (Arabic) or 简体中文 (Chinese). Each person chooses their own.',
      '<b>Your account.</b> Your name and role. Opens Customise menu, the Simulator (administrators), Classic look, Change password and Sign out.',
      '<b>Main menu.</b> The Wall Pro pages on top, Settings below. You only see the pages your role allows.'] }],
    tips: [['💡', 'Prefer the older layout? Open your account menu and choose <b>Classic look</b>. Every feature is the same in both looks.'],
      ['🧭', 'The menu can be folded to icons only, and <b>Customise menu</b> (bottom of the menu) hides pages you never use. Hidden pages are still there for others.']] },
  { id: 'signin', title: 'Sign in, password and roles', minutes: 3,
    lead: 'Everyone signs in with their own user name, so the event log shows who did what. What you can change depends on your role.',
    shots: [{ img: 'signin', cap: 'The sign-in page.', pins: ['<b>User.</b> Your user name, given by your administrator.', '<b>Password.</b> Your password. The first time, choose your own (see below).', '<b>Sign in.</b> Opens the console.', '<b>Forgot password?</b> Sends a link to choose a new password to your account\'s email address. No email on the account? An administrator sets a new password for you.'] }],
    steps: [
      ['Open the address', 'On the controller itself open <code>http://localhost:8080</code>. From another PC on the network open <code>http://&lt;controller name or address&gt;:8080</code>. Chrome and Edge work best.'],
      ['Sign in', 'Type your user name and password and press <b>Sign in</b>. A new controller starts with the user <b>admin</b> and the password <b>admin</b>.'],
      ['Choose your own password', 'The first time, Wall Pro asks for a new password (8 characters or more, unless your administrator asked for longer). You cannot go on until it is changed.', 'first-password'],
      ['Two-step sign-in (if switched on)', 'If your administrator switched on two-step sign-in, the page also asks for the 6-digit code from your authenticator app.']],
    more: `<h3>What each role can do</h3><table class="t"><tr><th>Role</th><th>Can do</th></tr>
      <tr><td><b>Operator</b></td><td>Recall layouts, move, swap and resize windows, show messages, control cameras and PCs, start recordings. Cannot add sources or save new layouts.</td></tr>
      <tr><td><b>Editor</b></td><td>Everything an operator can, and adds sources, makes layouts, schedules and alarms, and sets up displays.</td></tr>
      <tr><td><b>Administrator</b></td><td>Everything, including users and access, the licence, system settings, the API key and backups.</td></tr></table>
      <p>An administrator can also limit a person to some walls, sources or layouts, or take away the right to record. If a button in this guide is missing on your screen, your role or your rights do not include it.</p>`,
    tips: [['🔒', 'Change your password any time from your account menu (top right) → <b>Change password</b>.']] }
]},
{ group: 'Wall control', icon: '🖥', topics: [
  { id: 'wall', title: 'The Wall control page', minutes: 4,
    lead: 'Wall control is where you decide what the wall shows. While <b>Live</b> is on, every change goes to the wall at once, and every change can be undone.',
    shots: [{ img: 'wall', cap: 'Wall control on the demo site: the layout “Day shift” on a wall of 8 displays (4 across, 2 down).', pins: [
      '<b>Preview.</b> The picture, address and status of the source you clicked in the list, with <b>Add to wall</b> (and <b>Camera</b> or <b>Control</b> when the source has them). ▾ folds it away for a longer list.',
      '<b>Find a source.</b> Search by name, or press a kind: Inputs, Cameras, PCs, Web, Media, Overlays, Sharing, Test. ★ shows your favourites; the list below picks a folder.',
      '<b>Sources.</b> Everything that can go on the wall. Drag one onto the wall, or press <b>+</b>. The ☆ adds it to your favourites.',
      '<b>Layout tabs.</b> One tab per saved layout. Click a tab to put that layout on the wall; the green dot marks the layout on the wall now. <b>+ New layout</b> is at the end.',
      '<b>Tools.</b> Undo and Redo, snapping, Message…, Quick layouts, Grid…, Clear wall and Save as….',
      '<b>Take control.</b> Reserves the wall for you, so other operators cannot change it until you release it or hand it over.',
      '<b>Live.</b> On: every change goes to the wall at once. Off (Preview): you prepare changes first, then press <b>Take to wall</b>.',
      '<b>The wall.</b> A live picture of the wall. Each rectangle is a window; the grey numbers are the displays.',
      '<b>Zoom.</b> − and + zoom into the wall drawing (also <kbd>Ctrl</kbd> + mouse wheel), <b>Fit</b> shows all of it. <b>Live beside</b> shows what the wall shows now while you edit another layout.',
      '<b>Status line.</b> The layout on the wall, the layout you are editing and its number of windows, and the wall\'s size.',
      '<b>Layout settings.</b> Name, description and background of the layout, and its windows from front to back. Click a window to see its own settings.'] }],
    tips: [['↩️', 'Made a mistake? <kbd>Ctrl</kbd> + <kbd>Z</kbd> (or <b>Undo</b>) steps back through every change, also on the wall.'],
      ['🐢', 'On a slow connection, untick <b>Live</b> beside the source search: the thumbnails stop updating and the page stays quick.']] },
  { id: 'place', title: 'Put a source on the wall', minutes: 3,
    lead: 'A window is a source placed on the wall. Each source is added once on Sources, then used in as many windows and layouts as you like.',
    shots: [{ img: 'place', cap: 'A camera chosen in the list: its picture, address and status show in the preview above.', pins: [
      '<b>The chosen source.</b> Click a source\'s name to check its picture and signal before you use it.',
      '<b>Add to wall.</b> Puts it on the wall in the emptiest display or grid cell.',
      '<b>Drag or +.</b> Drag the source to exactly where you want it on the wall, or press <b>+</b> for the emptiest place. While Live is on, the new window is on the wall straight away.'] }],
    steps: [
      ['Find the source', 'Type part of its name in the search box, or press a kind such as <b>Cameras</b>. A green dot on a thumbnail means the source has a picture.'],
      ['Put it on the wall', 'Drag it onto the wall, press <b>+</b> beside it, or double-click it. To replace what a window shows, drop the source onto that window.'],
      ['Size it', 'Drag the window\'s corners, or double-click it to fill its display (again: the whole wall).', '', '#windows']],
    tips: [['⭐', 'Use the ☆ on sources you need every day. ★ at the top of the list then shows only them.']] },
  { id: 'windows', title: 'Move, resize and arrange windows', minutes: 4,
    lead: 'Click a window to select it. Drag it to move it, drag its corners to resize it. Its settings open on the right.',
    shots: [{ img: 'window', cap: 'The window “Main gate” selected: its frame on the wall and its settings on the right.', pins: [
      '<b>The selected window.</b> Drag to move, drag a corner to resize. <kbd>Shift</kbd> keeps the shape, <kbd>Alt</kbd> places it freely.',
      '<b>Snapping.</b> While you drag, windows jump to whole displays, halves or quarters, or to the grid. Choose <b>Snap off</b> to place them freely.',
      '<b>Source.</b> Change what this window shows without moving it.',
      '<b>Position and size.</b> In wall pixels. <b>Fit to display</b> and <b>Full wall</b> in one click.',
      '<b>Locked.</b> A locked window cannot be moved, resized or removed by mistake.',
      '<b>Layer.</b> Which window is in front when windows overlap.',
      '<b>Done.</b> Back to the layout\'s settings.'] }],
    more: `<h3>Keys</h3><table class="t"><tr><th>Keys</th><th>What they do</th></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>Z</kbd> / <kbd>Ctrl</kbd>+<kbd>Y</kbd></td><td>Undo / redo</td></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>C</kbd> / <kbd>Ctrl</kbd>+<kbd>V</kbd></td><td>Copy and paste windows, also into another layout</td></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>D</kbd></td><td>Duplicate</td></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>A</kbd></td><td>Select all</td></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>G</kbd> (with <kbd>Shift</kbd>: ungroup)</td><td>Group windows so they move together</td></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>L</kbd></td><td>Lock</td></tr>
      <tr><td><kbd>Delete</kbd></td><td>Remove the window (the source stays on Sources)</td></tr>
      <tr><td>Arrow keys (with <kbd>Shift</kbd>)</td><td>Nudge 10 pixels (100 pixels)</td></tr></table>
      <p><b>Double-click</b> a window to fill the grid cells it covers (when a grid is set), again to fill its display, again for the whole wall. <b>Shift</b>- or <b>Ctrl</b>-click, or drag across the empty wall, selects several windows; the panel then offers align, same size and group.</p>`,
    tips: [['💡', 'The full list of keys is always under <b>Shortcuts</b> at the bottom of the layout settings.']] },
  { id: 'window-settings', title: 'Window settings: picture, label, border, sound', minutes: 4,
    lead: 'Each window has its own settings. They change only this window in this layout; the source itself stays as it is.',
    shots: [{ img: 'window-settings', cap: 'All the settings of a window (scrolled down).', pins: [
      '<b>Appearance.</b> Picture shape (stretch, fit with bars, or fill and crop), rotation, mirror, upside down and opacity.',
      '<b>Picture.</b> Brightness, contrast, saturation, colour temperature, sharpness and more.',
      '<b>Label.</b> Show the source\'s name, or your own text, in a corner of the window.',
      '<b>Border.</b> A coloured border and its width. <b>Flash the border</b> draws attention, for example for an alarm.',
      '<b>Sound.</b> Play this window\'s sound on the wall and set its level.',
      '<b>Split and carousel.</b> Split one window into 2, 3, 4 or 9 parts, or let it show several sources in turn.',
      '<b>Crop and zoom.</b> Show only part of the picture, for example one corner of a camera.',
      '<b>Remove window.</b> Takes the window off this layout.'] }],
    steps: [
      ['Crop and zoom into a picture', 'Select the window and press <b>Crop and zoom…</b>. Drag the frame over the part you want and press <b>Apply</b>. <b>Save as this source\'s default</b> makes every new window of that source start with the same crop.'],
      ['Save a look as a style', 'Set a border and label you like, then press <b>Save as style…</b>. Apply it to other windows from <b>Style</b> in one click.']],
    tips: [['🔈', 'Only one or two windows usually play sound. The <b>Wall volume</b> under Sound sets the level of the whole wall.']] },
  { id: 'quick-grid', title: 'Quick layouts and grids', minutes: 4,
    lead: 'Arrange many windows in one click, or split the wall or a display into equal cells that windows snap to.',
    shots: [{ img: 'quick-layouts', cap: 'Quick layouts: the windows already on the wall are arranged into the cells, the biggest window into the biggest cell.', pins: [
      '<b>Layout over.</b> The whole wall, each display, or one display.',
      '<b>Arrangements.</b> One click arranges the windows. Undo puts everything back.',
      '<b>Edit cells…</b> Draw your own arrangement of cells.',
      '<b>Fill empty cells…</b> Choose sources for the cells that are still empty.'] },
      { img: 'grid', cap: 'Grid: here every display is split into 2 × 2, and four cameras fill the cells.', pins: [
      '<b>Grid over.</b> The displays (each one on its own) or the whole wall.',
      '<b>Which displays.</b> All displays, or only one, so grids can be mixed.',
      '<b>Columns and rows.</b> The number of cells.',
      '<b>Fill the grid.</b> Tick the sources in the order you want them in the cells.',
      '<b>Apply.</b> Puts the grid (and the sources) on the wall.'] }],
    steps: [
      ['Make a grid', 'Press <b>Grid…</b>, choose where it goes, set the columns and rows, and press <b>Apply</b>.'],
      ['Fill it at once', 'Before you press Apply, tick the sources under <b>Fill the grid with these sources</b>, in the order you want them.'],
      ['Mix grids', 'Use Grid again on another display: for example display 7 split 2 × 2 for four cameras, the others whole.']],
    tips: [['🧲', 'The grid stays even with snapping off: double-click a window to fill the cells it covers, or double-click a source to put it in the emptiest cell.']] },
  { id: 'message', title: 'A message on the wall', minutes: 2,
    lead: 'A message is a text band over everything on the wall, for announcements and emergencies. It needs no layout change.',
    shots: [{ img: 'message', cap: 'Writing a message.', pins: [
      '<b>Message.</b> The text, shown over everything on the wall.',
      '<b>Kind.</b> Information (blue), Warning (amber) or Emergency (red).',
      '<b>Where.</b> A band at the bottom, top or middle, or the full screen.',
      '<b>Show on.</b> Repeated on each display, or one message across the entire wall.',
      '<b>Take it down after.</b> Minutes until it goes away by itself (0 = when someone clears it).',
      '<b>Show it.</b> Puts it on the wall at once.'] },
      { img: 'message-wall', cap: 'The message on the wall, and “Message on the wall” in the top bar.', pins: ['<b>Message on the wall.</b> Shows while a message is up. Click it to take the message down.', '<b>The message.</b> Here a warning band at the bottom, across the entire wall.'] }],
    tips: [['🚨', 'Alarms can show an emergency message by themselves, for example when a fire panel calls Wall Pro. See <b>Alarms</b>.']] }
]},
{ group: 'Layouts and schedules', icon: '🧩', topics: [
  { id: 'layouts', title: 'Work with layouts', minutes: 4,
    lead: 'A layout is a saved arrangement of windows. Recalling a layout replaces what is on the wall in one step, with a short fade.',
    shots: [{ img: 'layouts', cap: 'Layouts and schedules: the demo site\'s layouts in their folders.', pins: [
      '<b>New layout and Import….</b> Start a layout from an empty wall or from a copy of the current one, or load a layout file exported from this or another controller.',
      '<b>Folders and filters.</b> Show one folder, your favourites, or the layouts in the tour, scheduled or locked.',
      '<b>A layout.</b> A small drawing of its windows, its description and folder. <b>On the wall</b> marks the layout on the wall now.',
      '<b>Recall to wall.</b> Puts the layout on the wall.',
      '<b>Edit, Duplicate, Delete.</b> Edit opens it in Wall control. The layout on the wall cannot be deleted.',
      '<b>⋯</b> Move to a folder, export to a file, or lock it so only administrators can change it.'] },
      { img: 'save-as', cap: 'Save as…: the arrangement on the wall becomes a new layout.', pins: ['<b>Name.</b> A name operators will recognise, such as “Night watch”.', '<b>Description.</b> Optional: what it is for.', '<b>Save.</b> The new layout gets its own tab above the wall.'] }],
    steps: [
      ['Save what is on the wall', 'Changes to a layout are kept as you make them. To keep the old one, press <b>Save as…</b> on Wall control and give the new arrangement a name.', 'save-as'],
      ['Keep the list tidy', 'Put layouts in folders (⋯ → Move to folder), for example Daily, Security and Events, and use ☆ for the ones you recall most.'],
      ['Check the wiring after installation', 'Every controller has three ready layouts: <b>Test pattern</b>, <b>Display numbers</b> and <b>Meeting room</b>. Display numbers shows each display\'s number, to check every cable goes to the right screen.']],
    tips: [['🔒', 'Lock the layouts your whole team relies on. Only administrators can change, unlock or delete a locked layout.']] },
  { id: 'schedules', title: 'Layout tour, schedules and maintenance', minutes: 4,
    lead: 'Show layouts in turn, change the wall by the clock, and pause alarms during planned work. Schedules run on the controller, even when no browser is open.',
    shots: [{ img: 'schedules', cap: 'The bottom of Layouts and schedules on the demo site.', pins: [
      '<b>Layout tour.</b> Tick layouts, set the seconds per layout, press <b>Start tour</b>. Recalling a layout by hand stops the tour.',
      '<b>Schedules.</b> What happens, on which days, at what time. The switch pauses a schedule without deleting it.',
      '<b>New schedule.</b> Choose what happens (a layout, screens on or off, a control command, a recording, restart or shut down), the days and the time, then <b>Add schedule</b>.',
      '<b>Maintenance.</b> Pauses health alerts and signal alarms for a number of minutes, or every week at set times. Everything is still written to the event log.'] }],
    steps: [
      ['Change the wall every morning', 'Under Schedules choose the layout (for example Day shift), <b>Mon–Fri</b> and <b>07:00</b>, then press <b>Add schedule</b>.'],
      ['Switch the screens off at night', 'Choose <b>Turn screens off</b>, the days and the time. Add a second schedule with <b>Turn screens on</b> for the morning.'],
      ['Other days', 'Every day, Mon–Fri, Sat–Sun, one weekday, days of the month (for example the 1st and the last day), or once on a date.']],
    tips: [['🕒', 'Schedules follow the controller\'s clock. Check it on <b>System</b> if a schedule runs at the wrong time.']] }
]},
{ group: 'Sources', icon: '🎥', topics: [
  { id: 'sources', title: 'The Sources page', minutes: 3,
    lead: 'A source is anything the wall can show. Add each one once; it can then be used in any number of windows and layouts.',
    shots: [{ img: 'sources', cap: 'Sources on the demo site.', pins: [
      '<b>Add a source.</b> Upload a video, image or PDF, import sources from a file, find cameras on the network, or add any kind of source by hand.',
      '<b>Filters.</b> All, on the wall now, needing attention (no signal), or not on any wall.',
      '<b>Search and folders.</b> Find by name, address or folder. <b>Live previews</b> keeps the thumbnails updating.',
      '<b>A source.</b> Its picture, kind, address, format and status.',
      '<b>Use, Edit, Delete, ⋯</b> Use opens Wall control with the source ready to place; ⋯ has Duplicate, Move to folder and Export.'] }],
    more: `<h3>Kinds of source</h3><table class="t"><tr><th>Kind</th><th>Use it for</th><th>What you enter</th></tr>
      <tr><td><b>IP stream or camera</b></td><td>CCTV cameras, encoders, IPTV (RTSP, HLS, UDP, SRT)</td><td>Stream address, optional backup address</td></tr>
      <tr><td><b>Web page</b></td><td>Dashboards, maps, web applications</td><td>Web address, size, zoom, reload</td></tr>
      <tr><td><b>Another PC's screen (VNC)</b></td><td>A workstation's screen over the network</td><td>Address and VNC password</td></tr>
      <tr><td><b>Remote desktop (RDP)</b></td><td>A Windows PC or server session</td><td>Address, user, password, size</td></tr>
      <tr><td><b>HDMI / SDI capture input</b></td><td>Anything plugged into the controller's capture card</td><td>Nothing: inputs appear by themselves</td></tr>
      <tr><td><b>An application window or monitor of this PC</b></td><td>A program running on the controller</td><td>Part of the window title, or the monitor</td></tr>
      <tr><td><b>Video, image or PDF file</b></td><td>Media played from the controller</td><td>The file</td></tr>
      <tr><td><b>Clock</b>, <b>Text ticker</b></td><td>Time and date; scrolling text or news headlines</td><td>Format and colours; the text or an RSS address</td></tr>
      <tr><td><b>Source cycle</b></td><td>Several sources in turn in one window</td><td>The sources and the seconds for each</td></tr></table>
      <p><b>Operator PC</b> (the Hipersign Operator app) is a licence add-on. <b>Wireless sharing</b> from laptops and phones (browser, AirPlay, Miracast) is part of Meet Pro.</p>`,
    tips: [['🗂', 'Tick several sources to move them to a folder or export them together. <b>Import…</b> loads sources exported from another controller.'],
      ['⚠️', 'Deleting a source removes it from every layout that uses it.']] },
  { id: 'add-source', title: 'Add a camera, PC or web page', minutes: 3,
    lead: 'Press Add source, give the source a name operators will recognise, choose its type, and fill in its address.',
    shots: [{ img: 'add-source', cap: 'Adding a camera by its stream address.', pins: [
      '<b>Name.</b> For example the camera\'s place: “Main gate”.',
      '<b>Type.</b> The fields below change to match it.',
      '<b>Stream address.</b> The camera\'s RTSP address (from the camera\'s manual or web page), or an HLS, UDP or SRT address.',
      '<b>Backup address.</b> Optional: used if the main stream fails.',
      '<b>Transport and reconnect.</b> TCP is the safe choice. The stream reconnects by itself after the seconds you set.',
      '<b>Add source.</b> The source is ready to put on the wall.'] }],
    steps: [
      ['Many cameras at once', 'Most IP cameras support ONVIF: press <b>Find cameras</b> on Sources, and Wall Pro finds them on the network and reads their stream addresses for you. You only type the camera\'s user name and password.'],
      ['A PC\'s screen', 'Choose <b>Another PC\'s screen (VNC)</b> or <b>Remote desktop (RDP)</b> and type the PC\'s address. You can then work on that PC from the console with <b>Control</b>, while the wall keeps showing it.'],
      ['A video, image or PDF', 'Press <b>Upload video, image or PDF</b> on Sources and choose the file. A PDF can be paged through on the wall.']],
    tips: [['🎯', 'A 1080p stream is enough for most windows. Keep 4K streams for windows that span several displays: they use much more of the graphics card.']] }
]}
];
