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
      <p><b>Double-click</b> a window to fill the grid cells it covers (when a grid is set), again to fill its display, again for the whole wall. More double-clicks take it back to its display and then its cells. <b>Shift</b> + double-click fills the free space around it. <b>Shift</b>- or <b>Ctrl</b>-click, or drag across the empty wall, selects several windows; the panel then offers align, same size and group.</p>`,
    tips: [['💡', 'The full list of keys is always under <b>Shortcuts</b> at the bottom of the layout settings.']] },
  { id: 'window-settings', title: 'Window settings: picture, label, border, sound', minutes: 4,
    lead: 'Each window has its own settings. They change only this window in this layout; the source itself stays as it is.',
    shots: [{ img: 'window-settings', cap: 'The settings of a window: appearance, picture, label and border.', pins: [
      '<b>Appearance.</b> Picture shape (stretch, fit with bars, or fill and crop), rotation, mirror, upside down and opacity.',
      '<b>Picture.</b> Brightness, contrast, saturation, colour temperature, sharpness and more.','s name, or your own text, in a corner of the window.',
      '<b>Border.</b> A coloured border and its width. <b>Flash the border</b> draws attention, for example for an alarm.'] },
      { img: 'window-settings-2', cap: 'The rest of the settings, further down.', pins: ['s sound on the wall and set its level.',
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
    tips: [['🚨', 'Alarms can show an emergency message by themselves, for example when a fire panel calls Wall Pro. See <a href="#alarms">Alarms</a>.']] },
  { id: 'routing', title: 'Routing: swap pictures in two clicks', minutes: 3,
    lead: 'Routing changes what a window shows without moving anything. It suits operators who only swap pictures in a fixed layout, and control desks with many walls.',
    shots: [{ img: 'routing', cap: 'Routing, Wall view: window 3 is chosen and waits for a source.', pins: [
      '<b>Wall view or Matrix.</b> Two ways to route: on a drawing of the walls, or in a grid.',
      '<b>The wall.</b> Every window of the layout on the wall, numbered in reading order. Click one to choose it. Every wall of the controller is drawn here.',
      '<b>The chosen window.</b> Waiting for its new source.',
      '<b>Sources.</b> Click one to send it to the chosen window, or drag it onto any window.'] },
      { img: 'routing-matrix', cap: 'Routing, Matrix: sources down the side, windows across the top.', pins: ['<b>Matrix.</b> A dot shows which source is in which window. Click a cell to send that source to that window.'] }],
    tips: [['🎛', 'Control systems do the same with the <code>ROUTE</code> command, using the same window numbers. See <a href="#api">API and control</a>.']] }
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
    tips: [['🎯', 'A 1080p stream is enough for most windows. Keep 4K streams for windows that span several displays: they use much more of the graphics card.']] },
  { id: 'cameras', title: 'Find cameras, move PTZ cameras, control a PC', minutes: 4,
    lead: 'Most IP cameras speak ONVIF, so Wall Pro finds them on the network and reads their stream addresses for you. Cameras that pan, tilt and zoom, and PCs on the wall, can be controlled from the console.',
    shots: [{ img: 'find-cameras', cap: 'Find cameras: the cameras found on the network.', pins: [
      '<b>Cameras found.</b> Name, model and address of each ONVIF camera on this network, after a few seconds.',
      '<b>Add.</b> Signs in to the camera and adds it as a source.',
      '<b>Camera on another network?</b> Type its address when it is behind a router.'] },
      { img: 'camera-login', cap: 'Signing in to the camera and choosing its stream.', pins: ['<b>User name and password.</b> The camera\'s own user (often an ONVIF user set in the camera\'s web page).', '<b>Sign in to the camera.</b> Checks the password and lists its streams.', '<b>Add camera.</b> The camera becomes a source, ready for the wall.'] },
      { img: 'ptz', cap: 'Moving a PTZ camera from the console.', pins: ['<b>The camera picture.</b> Live, while you move it.', '<b>Pan and tilt.</b> Hold an arrow to move; ⌂ goes to the home position. The arrow keys work too.', '<b>Zoom.</b> − and + (or the − and + keys).', '<b>Presets.</b> Jump to a saved view. Type a name and press Save to keep the current one.'] }],
    steps: [
      ['Find and add cameras', 'On <b>Sources</b> press <b>Find cameras</b>, press <b>Add</b> beside a camera, type its user name and password, press <b>Sign in to the camera</b>, then <b>Add camera</b>.'],
      ['Move a PTZ camera', 'Cameras that move have a <b>Camera</b> button, in the Wall control preview and on Sources. It opens the camera picture with arrows, zoom and presets.'],
      ['Control a PC', 'VNC, RDP and web page sources have a <b>Control</b> button. It opens the remote screen: click the picture, then type. Your keyboard and mouse go to that PC while the wall keeps showing it. One person controls a PC at a time; press <b>Close</b> when you finish.']],
    tips: [['🔐', 'Camera passwords are kept on the controller only. They never reach an operator\'s browser.']] },
  { id: 'many-cameras', title: 'Many cameras: small pictures and second streams', minutes: 3,
    lead: 'A camera picture used to be decoded and drawn at its full size, even in a small window. Two settings let one controller show many more cameras.',
    shots: [{ img: 'camera-settings', cap: 'Displays: the two camera settings.', pins: [
      '<b>Camera pictures.</b> Only as large as their windows (more cameras), or always the full picture.',
      '<b>Second streams.</b> Cameras with a small second stream use it in windows narrower than this.'] }],
    steps: [
      ['Pictures only as large as their windows', 'On <b>Displays</b>, <b>Camera pictures</b> is set to <b>Only as large as their windows (more cameras)</b>. Each camera picture is made smaller before it reaches the graphics card, so a camera in a small window costs much less. <b>Always the full picture</b> turns this off.'],
      ['A second stream for small windows', 'Most IP cameras send two streams: the main one (for example 1920×1080) and a small one (for example 640×360). Type the small one in <b>Small second stream for small windows (optional)</b> when you add or edit the camera; <b>Find cameras</b> fills it in by itself. The wall shows the small stream while all the camera\'s windows are small, and the main stream as soon as one window is made larger. The old picture stays until the new one plays, so the window never goes black.'],
      ['When a window counts as small', 'On <b>Displays</b>: <b>Cameras with a second stream use it in windows narrower than, pixels (0 = never)</b>. 960 is a good start.'],
      ['Measure what a controller can do', 'Hipersign\'s load test tool starts test cameras on a laptop, puts 200 or more of them on the wall and reports the frame rate, processor, memory and missed pictures. Ask Hipersign support to run it on your V-Server.']],
    tips: [['🎯', 'Snapshots, recordings and the frozen and black picture alarms work with both streams.'],
      ['💡', 'If a camera\'s small stream does not start, the wall keeps its main stream and tries the small one again after 5 minutes.']] },
]},
{ group: 'Displays and sound', icon: '📺', topics: [
  { id: 'displays', title: 'Wall setup and outputs', minutes: 4,
    lead: 'The Displays page says how big the wall is and which outputs of the graphics cards drive it. It is usually set once, when the wall is installed.',
    shots: [{ img: 'displays', cap: 'Displays: the demo site\'s wall of 4 × 2 displays.', pins: [
      '<b>Displays or LED wall.</b> Panels and projectors, or an LED wall fed through an LED processor or sending card.',
      '<b>Wall name and display resolution.</b> The resolution of each display, for example 1920×1080 or 4K.',
      '<b>Columns and rows.</b> How many displays across and down.',
      '<b>Bezel compensation, fade, labels.</b> Hide the picture behind the display frames, set the fade between layouts, and the size of window labels.',
      '<b>Outputs.</b> Which output of which graphics card shows which display. Wall Pro says when another card is needed.',
      '<b>Apply to wall.</b> Saves the setup. Windows scale with the wall.',
      '<b>Add another wall.</b> A second set of displays on the same controller, with its own layouts.'] }],
    steps: [
      ['Check the cabling', 'Recall the layout <b>Display numbers</b>: each display shows its number. If two are swapped, swap their outputs here or the cables.'],
      ['Arrange the monitors in Windows', 'In Windows display settings, arrange the monitors in the same grid as the wall.'],
      ['More than one wall', 'Press <b>Add another wall</b>, name it and choose its size, then pick its outputs. Choose the wall to work on in the wall menu at the top of the console.']],
    more: `<p><b>EDID</b> (Windows controllers) sets what each output tells the graphics card about its screen, and what each capture input tells the laptop or player plugged into it. <b>Display nodes</b> (an add-on) put displays anywhere on the network, each with a small Windows PC or Android box.</p>`,
    tips: [['🖥', 'Each output is one display. A wall of 8 displays needs 8 outputs, for example two graphics cards with 4 outputs each.']] },
  { id: 'screen-power', title: 'Switch the screens on and off', minutes: 2,
    lead: 'Wall Pro switches the physical screens over the network or RS232, by hand, by schedule or when an alarm starts. Most professional displays and projectors support one of these.',
    shots: [{ img: 'screen-power', cap: 'Adding a screen to switch.', pins: [
      '<b>Name.</b> For example “Display 1”.',
      '<b>Control.</b> Samsung MDC, LG, PJLink (projectors and many displays) or Wake-on-LAN (on only).',
      '<b>Connection.</b> Over the network or RS232.',
      '<b>Address.</b> The screen\'s IP address, or its ID on the RS232 chain.',
      '<b>MAC address.</b> Optional: lets the controller wake a screen that switches its network off in standby.',
      '<b>Add screen.</b> It appears under <b>Screen power</b> with its own on and off buttons.'] }],
    tips: [['🌙', 'Add two schedules, <b>Turn screens off</b> at night and <b>Turn screens on</b> in the morning, to save power. See <a href="#schedules">schedules</a>.']] },
  { id: 'led', title: 'LED processors', minutes: 2,
    lead: 'Wall Pro runs the NovaStar processors behind LED walls every day: brightness, blackout, freeze, presets and inputs, with a day and night brightness schedule.',
    shots: [{ img: 'led-add', cap: 'Adding a NovaStar processor.', pins: [
      '<b>Name and model.</b> VX Pro, VX, VX4S / NovaPro HD or an MCTRL sending box.',
      '<b>IP address.</b> The processor\'s address on this network (the port is filled in for the model).',
      '<b>Brightness schedule.</b> The brightness to set at each time, on the days you tick, for example 80 % by day and 30 % at night.',
      '<b>Add.</b> The processor gets its own card with brightness, blackout, freeze, presets and inputs.'] }],
    tips: [['🔧', 'Set the LED up once with NovaLCT (receiving cards, mapping, calibration); Wall Pro runs it after that, also from Telnet (<code>LED &lt;name&gt; BRIGHTNESS 40</code>) and the API.']] },
  { id: 'audio', title: 'Sound on the wall', minutes: 2,
    lead: 'Choose which windows play sound, how loud, and through which speakers.',
    shots: [{ img: 'audio', cap: 'Audio on the demo site.', pins: [
      '<b>Wall output.</b> The volume of the whole wall, mute, and the speakers it plays through.',
      '<b>Sound from windows.</b> Switch on the windows whose sound should play; several are mixed. A priority lets only the highest one with a picture play.',
      '<b>Sound for HDMI inputs.</b> Match each capture input with its audio input once.'] }],
    tips: [['🔇', 'RTSP cameras and remote screens carry no sound; that is shown beside them.']] }
]},
{ group: 'Alarms, recordings and AI', icon: '🚨', topics: [
  { id: 'alarms', title: 'Alarms', minutes: 5,
    lead: 'An alarm switches the wall when something happens: a fire panel or access system calls Wall Pro, a camera loses its picture, a display is disconnected. When the alarm ends, the previous layout comes back.',
    shots: [{ img: 'alarms', cap: 'Alarms: one alarm on now, and the rules.', pins: [
      '<b>Add alarm rule.</b> A new rule: what starts it and what happens.',
      '<b>On now.</b> Alarms that are on, and those nobody has acknowledged yet.',
      '<b>The rules.</b> What starts each one, what it does, and how it ends. <b>Test</b> starts it for a moment.',
      '<b>From another system.</b> The web address a fire panel, access control, VMS or SCADA calls, with the API key.'] },
      { img: 'alarm-rule', cap: 'An alarm rule.', pins: [
      '<b>Name.</b> Used in the web address and in commands.',
      '<b>Starts when.</b> An HTTP call or ALARM command, a source losing or getting back its signal, a frozen or black picture, a display disconnected, or any health alert.',
      '<b>What happens.</b> A layout put on the wall, and sources outlined in blinking red.',
      '<b>Emergency message.</b> Shown across the wall while the alarm is on.',
      '<b>Record.</b> Record the wall or the watched source while the alarm is on.',
      '<b>Ends.</b> When cleared, or by itself after some seconds. A higher priority takes the wall when several alarms are on.'] }],
    steps: [
      ['When an alarm starts', 'The wall switches, <b>Alarm: …</b> with its name blinks in the top bar and an alert is sent if set. Press it to see the alarm.'],
      ['Acknowledge and clear', 'On <b>Alarms</b>, <b>Acknowledge</b> says someone is looking; <b>Clear</b> ends it and brings the previous layout back. Signal alarms end by themselves when the picture comes back.'],
      ['Start it from another system', 'Most fire panels, access control, VMS (Milestone, Genetec, Hikvision) and SCADA systems can call a web address. Copy it from the Alarms page; add <code>&amp;state=clear</code> to end the alarm. Over Telnet or RS232: <code>ALARM Fire zone 3</code>.']],
    tips: [['🛠', 'During planned work, start <b>Maintenance</b> on Layouts &amp; schedules: signal alarms and alerts stay quiet, and everything is still logged.']] },
  { id: 'recordings', title: 'Record the wall', minutes: 3,
    lead: 'Record the whole wall, part of it, or one source, also one that is not on the wall. The video is saved as MP4 on the controller.',
    shots: [{ img: 'record', cap: 'Starting a recording.', pins: [
      '<b>What to record.</b> The whole wall, a part of it (drag the frame), or one source.',
      '<b>Name.</b> Optional, to find it later.',
      '<b>Stop after.</b> Until someone stops it, or after 15 minutes to 24 hours.',
      '<b>Quality.</b> Low, standard or high (sharp text, larger files).',
      '<b>Start recording.</b> It runs on the controller, even when nobody has the page open.'] },
      { img: 'recordings', cap: 'Recordings: the list, the space used, and where and how they are saved.', pins: [
      '<b>Picture of the wall and Record….</b> A PNG of the wall now, or a new recording.',
      '<b>Recording now, saved, space.</b> What is recording and how much room is left.',
      '<b>The recordings.</b> Play, download, rename, keep, or play back on the wall.',
      '<b>Where and how.</b> The folder (a second drive is best), quality, frame rate and file length.',
      '<b>Clean-up.</b> Delete recordings older than some days, or keep the folder under a size. Recordings marked Keep are never deleted.'] }],
    tips: [['💾', 'About 2.3 GB an hour for a 1080p recording. If the drive fills up, recording stops at 500 MB free and an alert is sent.'],
      ['📸', 'The REC mark in the top bar shows while anything records. Schedules and alarms can record too.']] },
  { id: 'wallai', title: 'Control Room Private AI', minutes: 4,
    lead: 'The private AI runs only on the controller (or your own Hipersign AI computer). No internet, no cloud: video, voice and data never leave your site. Every command comes back as a suggestion that you apply.',
    shots: [{ img: 'wallai', cap: 'Control Room Private AI.', pins: [
      '<b>Private, works offline.</b> The AI\'s state and the add-on licence. It is a yearly add-on, and can be tried during the trial.',
      '<b>Command the wall.</b> Type or say what to show, in English or Arabic, for example “Show cameras 1 to 4 on the left half”.',
      '<b>Ask the control room.</b> Questions about what happened, counted from the event log: “Which cameras failed most today?”',
      '<b>Reports.</b> A shift handover report now, or by itself at set times. An incident report is written when an incident ends.'] }],
    more: `<h3>What it needs</h3><table class="t"><tr><th>Feature</th><th>Hardware</th></tr>
      <tr><td><b>Basic private AI</b>: usual wall commands, counted answers, incidents, reports</td><td>Any controller; no AI model needed</td></tr>
      <tr><td><b>Text AI</b>: free wording, summaries</td><td>16 GB of memory or more (32 GB and an 8 GB graphics card recommended)</td></tr>
      <tr><td><b>Speech AI</b>: voice commands</td><td>16 GB of memory or more</td></tr>
      <tr><td><b>Vision</b>: watching cameras, searching recordings</td><td>An extra NVIDIA card with 12 GB or more, or a Hipersign AI computer</td></tr></table>
      <p>The <b>load guard</b> switches the heaviest AI feature off when the wall slows down or the PC is overloaded, and says so here, in the event log and by alert.</p>`,
    tips: [['✅', 'The AI never changes the wall by itself: it shows what it would do, and you press Apply.']] }
]},
{ group: 'Settings', icon: '⚙️', topics: [
  { id: 'users', title: 'Users and access', minutes: 4,
    lead: 'Give everyone their own account. The role decides what a person can change; their access decides which sources and layouts they can use.',
    shots: [{ img: 'users', cap: 'Users and access on the demo site.', pins: [
      '<b>Add user.</b> A new account with its first password.',
      '<b>The accounts.</b> Role, access, group, last sign-in and status. <b>Edit</b> changes a person; their account can be switched off without deleting it.',
      '<b>Sign-in.</b> Two-step sign-in for everyone, or sign-in with Active Directory.',
      '<b>Security.</b> HTTPS only for other computers, sign out when idle, password rules and locking after wrong passwords.'] },
      { img: 'user-edit', cap: 'Editing an operator: what she may use.', pins: [
      '<b>Name, sign-in name, password.</b> A new password here replaces the old one.',
      '<b>Role.</b> Administrator, Editor, Operator, or API client (for control systems).',
      '<b>What they may use.</b> All sources and layouts, or only some. They see and control only these.',
      '<b>May start recordings.</b> Untick to take away the right to record.',
      '<b>Account active.</b> Untick to stop the person signing in, keeping their history.'] }],
    tips: [['🏢', '<b>Single sign-on</b> lets people sign in with Microsoft 365, Google Workspace or another company account; their groups decide their role.'],
      ['🧭', '<b>Menus for roles</b> sets the menu each role starts with. It does not change what a role may open.']] },
  { id: 'licence', title: 'Licence and features', minutes: 2,
    lead: 'What this controller\'s licence includes, what was purchased, and the add-ons, read from the licence itself.',
    shots: [{ img: 'licence', cap: 'Licence and features.', pins: [
      '<b>Customer and Machine ID.</b> The Machine ID identifies this PC; Hipersign makes the licence for it.',
      '<b>Wall Pro.</b> The edition (Standard or Plus), and each feature it includes.',
      '<b>Add-ons.</b> Sold separately: Operator PCs, display nodes, the control-room AI. <b>Request a quote</b> asks Hipersign.',
      '<b>Print / PDF.</b> A page to send to your supplier.'] }],
    steps: [
      ['Activate a licence', 'On <b>System</b> → <b>Licence</b> press <b>Activate online</b>. With no internet, press <b>No internet?</b> and send the Machine ID to Hipersign, then <b>Add licence key</b>.']],
    tips: [['⏳', 'A new controller runs a 30-day trial with every feature. When a licence or trial ends, the wall keeps working and shows an “Unlicensed” mark.']] },
  { id: 'eventlog', title: 'Event log', minutes: 2,
    lead: 'Every change by people, schedules, control systems and the controller itself is written to the event log, with who did it and when.',
    shots: [{ img: 'eventlog', cap: 'The event log on the demo site.', pins: [
      '<b>Download CSV.</b> The log as a spreadsheet file.',
      '<b>Categories.</b> Show only layouts, sources, alarms, users, the engine and so on.',
      '<b>The events.</b> Time, who, category, what happened and the result.'] }],
    tips: [['🔎', 'Looking for who changed the wall? Choose <b>Layout</b> or <b>Window</b>. Problems with a camera? Choose <b>Source</b>.']] },
  { id: 'system', title: 'System, updates and backup', minutes: 4,
    lead: 'The System page shows the controller\'s health and holds its settings: updates, licence, clock, control systems, backup, alerts and SNMP.',
    shots: [{ img: 'system', cap: 'The top of the System page.', pins: [
      '<b>Wall engine.</b> The program that draws the wall: its state, graphics, frame rate and video playback. <b>Restart wall engine</b> if the wall stops.',
      '<b>Health.</b> Processor, memory, graphics, disk and how long it has run.',
      '<b>Updates.</b> The installed version; upload an update package (.wpu).',
      '<b>Language and licence.</b> The controller\'s language, and the licence state with the Machine ID.'] }],
    more: `<h3>Further down the page</h3><table class="t"><tr><th>Card</th><th>What it does</th></tr>
      <tr><td><b>Central management</b></td><td>Report to a central console, or be one (adds the Sites page).</td></tr>
      <tr><td><b>Clock</b></td><td>The time server; schedules follow this clock.</td></tr>
      <tr><td><b>Control server</b></td><td>The console\'s addresses from other PCs, and the data folder.</td></tr>
      <tr><td><b>Control systems</b></td><td>The API key, Telnet port and password, RS232 port and baud rate.</td></tr>
      <tr><td><b>Control room</b></td><td>When a taken wall is released, and who may take over.</td></tr>
      <tr><td><b>Backup and restore</b></td><td>Download a backup of every setting; restore it on this or a new controller.</td></tr>
      <tr><td><b>Alerts</b></td><td>Email and webhook when an input, the engine, a screen or the hardware has a problem.</td></tr>
      <tr><td><b>SNMP monitoring</b></td><td>For network monitoring systems; traps on problems.</td></tr>
      <tr><td><b>Diagnose and maintenance</b></td><td>Checks of this PC, a diagnose file for support, maintenance mode, stopping the engine.</td></tr></table>`,
    tips: [['💾', 'Download a backup after the wall is set up, and after big changes. Keep it off the controller.']] },
  { id: 'api', title: 'API and control systems', minutes: 3,
    lead: 'Crestron, AMX, Extron, a VMS or your own software can run the wall: the same commands work in the console, over Telnet, over RS232 and over HTTP with the API key.',
    shots: [{ img: 'api', cap: 'API and control.', pins: [
      '<b>The command console.</b> Type a command (try <code>HELP</code>) and press Run.',
      '<b>Ready-made commands.</b> Recall a layout, run any command, add a source to a display, set the volume. Each can be run here or copied as an HTTP call or a command.',
      '<b>Developer kit.</b> The API reference, the OpenAPI file, Python, JavaScript and C# clients, and the SNMP MIB.',
      '<b>Webhooks.</b> Tell another system when something happens, with signed JSON calls.'] }],
    more: `<h3>Common commands</h3><table class="t"><tr><th>Command</th><th>What it does</th></tr>
      <tr><td><code>LAYOUT RECALL "Day shift"</code></td><td>Puts a layout on the wall</td></tr>
      <tr><td><code>LAYOUT LIST</code></td><td>Lists the layouts</td></tr>
      <tr><td><code>ROUTE 3 "Main gate"</code></td><td>Shows a source in window 3</td></tr>
      <tr><td><code>AUDIO VOLUME 60</code>, <code>AUDIO MUTE</code></td><td>Wall volume and mute</td></tr>
      <tr><td><code>ALARM Fire zone 3</code>, <code>ALARMS?</code></td><td>Starts an alarm; lists alarms</td></tr>
      <tr><td><code>STATUS?</code></td><td>The controller\'s state</td></tr></table>`,
    tips: [['🔑', 'The API key is on <b>System</b> → <b>Control systems</b>. Make a new key if it was ever shared by mistake; the old one stops working.']] },
  { id: 'sites', title: 'Sites: many controllers from one console', minutes: 2,
    lead: 'One controller can be the central console for all the others, across sites: their state, problems, room use and events, and updates sent to all of them.',
    shots: [{ img: 'sites', cap: 'Sites on the demo site\'s central console, with one controller reporting.', pins: [
      '<b>Add a controller.</b> Makes a one-time code. On the other controller open System → Central management and type this console\'s address and the code.',
      '<b>Tabs.</b> Controllers, room use, events, shared sources and updates.',
      '<b>A controller.</b> Its site, state, walls and problems. Open its own console from here.'] }],
    steps: [['Make this controller the central console', 'On <b>System</b> → <b>Central management</b> tick <b>Use this server as the central console</b> and press Save. The <b>Sites</b> page appears in the menu.']],
    tips: [['🏷', 'Sites are part of Wall Pro Plus.']] },
  { id: 'redundant-pair', title: 'Redundant pair: a backup controller', minutes: 5,
    lead: 'Two V-Servers drive the same wall. The main one feeds each screen\'s first input, the backup the second. If the main one stops drawing, the backup switches the screens to its own input within about 10 seconds and carries on.',
    shots: [{ img: 'pair', cap: 'System: the Redundant pair card, before pairing.', pins: [
      '<b>Redundant pair.</b> Shows the role, both links and when the setup was last copied, once paired.',
      '<b>Make a pairing code.</b> Press it on the main controller.',
      '<b>Join a main controller.</b> Press it on the backup and type the address and code.'] },
      { img: 'screen-inputs', cap: 'A screen with its two inputs.', pins: [
      '<b>Control.</b> Samsung MDC, LG or PJLink can switch inputs.',
      '<b>Input of the main controller.</b> For example HDMI 1.',
      '<b>Input of the backup controller.</b> For example HDMI 2.',
      '<b>Controller output that feeds it.</b> Optional: lets the backup take over only this screen when that output fails.'] }],
    steps: [
      ['Connect both controllers to the screens', 'Cable every screen to both controllers: the main one to one input (for example HDMI 1), the backup to another (for example HDMI 2). Connect both to the network and, if you can, to each other over a second cable or network (the second link): then the backup does not take over when only one network fails.'],
      ['Set the screens\' inputs', 'On <b>Displays</b> → <b>Screen power</b>, edit each screen: choose Samsung MDC, LG or PJLink control, then <b>Input of the main controller</b> and <b>Input of the backup controller (redundant pair)</b>. With <b>Controller output that feeds it (optional)</b>, the backup takes over only that screen when one output of the main controller fails. The <b>Input</b> column shows the input each screen reports, with <b>Main</b> and <b>Backup</b> buttons to try it.'],
      ['Pair them', 'On the main controller open <b>System</b> → <b>Redundant pair</b> and press <b>This is the main controller: make a pairing code</b>. On the backup press <b>This is the backup: join a main controller</b>, type the main controller\'s address (and its address over the second link) and the 8-digit code. The code works once, for 10 minutes.'],
      ['Everything is copied', 'The backup gets the whole setup of the main one, camera passwords included: sources, layouts, schedules, alarms, users and screens, and every change within about a second. While it stands by, its console shows a banner and takes no changes: make them on the controller that drives the wall.'],
      ['Test it', 'Press <b>Test takeover</b>: the standby controller takes the wall as if the other one had failed. Check the screens, then press <b>Return the wall to the main controller</b>.'],
      ['After a failure', 'The backup drives the wall, runs the schedules, alarms and recordings, and sends an alert. It never gives the wall back by itself: once the main controller is repaired, press <b>Return the wall to the main controller</b>. Only one controller drives the wall at a time.']],
    tips: [['🌐', '<b>Shared address for operators and keypads (optional)</b>: an IP address that moves to whichever controller drives the wall, so operators and control systems always use one address.'],
      ['🏷', 'The redundant pair is part of Wall Pro Plus. The backup controller needs its own licence.'],
      ['📋', 'Every takeover and return is in the Event log, and under <b>Events</b> on the Redundant pair card.']],
    faq: [['The network between the controllers fails. Will both drive the wall?', 'No. With two links, the backup takes over only when the main one answers on neither link, or answers but is not drawing. If one link fails, nothing changes.']] },
]},
{ group: 'Help', icon: '🛟', topics: [
  { id: 'troubleshooting', title: 'Troubleshooting', minutes: 4,
    lead: 'The usual problems, and what to check first. Most answers start on System, where Diagnose checks the whole controller in one click.',
    faq: [
      ['A camera shows black or “no signal”', 'Open <b>Sources</b> and choose <b>Needs attention</b>. Check the camera answers on the network and its stream address and password (Edit). Try TCP instead of UDP. Add a backup address if the camera has a second stream.'],
      ['The wall does not change', 'Check <b>Live</b> is on in Wall control (Preview waits for <b>Take to wall</b>). If someone has taken control of the wall, the top shows who; an administrator can take over. On System, check the wall engine is <b>Running</b>, or press <b>Restart wall engine</b>.'],
      ['The wall is slow or jerky', 'Look at the engine frame rate in the top bar. Many 4K streams use a lot of the graphics card: use the cameras\' second (smaller) stream for small windows. System → <b>Diagnose</b> lists what to fix.'],
      ['A display shows the wrong part of the wall', 'Recall <b>Display numbers</b>. Swap the outputs on <b>Displays</b> or the cables, and arrange the monitors in Windows in the same grid as the wall.'],
      ['A schedule ran at the wrong time', 'Schedules follow the controller\'s clock: check it on <b>System</b> → <b>Clock</b>.'],
      ['A button in this guide is missing', 'Your role or your rights do not include it. Ask your administrator.'],
      ['I forgot my password', 'Press <b>Forgot password?</b> on the sign-in page if your account has an email address; otherwise an administrator sets a new one on <b>Users and access</b>.'],
      ['Support asks for a diagnose file', 'On <b>System</b> → <b>Diagnose and maintenance</b> press <b>Download the diagnose file</b> and send it. It holds no passwords.']] },
  { id: 'glossary', title: 'Words used in Wall Pro', minutes: 2,
    lead: 'The words this guide and the console use, in one place.',
    glossary: [
      ['Controller', 'The PC (for example a Hipersign V-Server) connected to the displays, that runs Wall Pro.'],
      ['Console', 'The web page where you run the wall, from any PC.'],
      ['Wall engine', 'The program on the controller that decodes the sources and draws the wall.'],
      ['Display', 'One screen of the wall, fed by one output of a graphics card.'],
      ['Source', 'Anything the wall can show: a camera, a PC, a capture input, a web page, a file.'],
      ['Window', 'A source placed on the wall, with its own size, position and settings.'],
      ['Layout', 'A saved arrangement of windows, recalled in one click.'],
      ['Grid', 'Equal cells that windows snap to, over the wall or over displays.'],
      ['Schedule', 'Something the controller does at set times, such as recalling a layout.'],
      ['Layout tour', 'Layouts shown one after another.'],
      ['Alarm', 'A rule that switches the wall when something happens.'],
      ['Routing', 'Changing the source in a window without moving anything.'],
      ['PTZ', 'A camera that pans, tilts and zooms.'],
      ['ONVIF', 'The common standard IP cameras use, so Wall Pro can find them.'],
      ['RTSP', 'The usual kind of camera stream address (rtsp://…).'],
      ['VNC / RDP', 'Ways to show and control another PC\'s screen over the network.'],
      ['Bezel compensation', 'Hiding the part of the picture behind the display frames.'],
      ['EDID', 'What a display tells the graphics card about itself.'],
      ['Take control', 'Reserving a wall so others cannot change it.'],
      ['API key', 'The password control systems use to send commands.'],
      ['Machine ID', 'The code that identifies a controller for its licence.']] }
]}
];
