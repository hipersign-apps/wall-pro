// 24 Dec 2026 (Adipoly: actual scenario demos for the touch kiosks): ready-made kiosks for real places, complete with
// pages of buttons and information cards, so a demo works at once with nothing else to prepare. The console's
// New kiosk window offers them; the kiosk is then edited like any other (names, prices, pictures, QR links).
// Shape: the screen each demo is made for (portrait or landscape); every demo also works on the other shape.
(function () {
  let n = 0; const id = () => 'kp' + (++n).toString(36) + Math.random().toString(36).slice(2, 6);
  // A button that opens an information card, and one that opens another page of buttons.
  const I = (label, icon, sub, info) => ({ label, icon, sub: sub || '', target: 'info:', info: Object.assign({ text: '', price: '', where: '', picture: '', qr: '', qrLabel: '' }, info) });
  const P = (label, icon, sub, title, subtitle, buttons) => ({ label, icon, sub: sub || '', __page: { title, subtitle, buttons } });
  // Turns the nested pages into the kiosk's list of pages (page:{id} targets).
  function build(d) {
    const pages = [];
    const walk = list => list.map(b => { if (!b.__page) return b; const p = { id: id(), title: b.__page.title, subtitle: b.__page.subtitle || '', buttons: [] }; pages.push(p); p.buttons = walk(b.__page.buttons); return { label: b.label, icon: b.icon, sub: b.sub, target: 'page:' + p.id }; });
    const buttons = walk(d.buttons);
    return { id: '', name: d.name, title: d.title, subtitle: d.subtitle, bg: d.bg, fg: d.fg, accent: d.accent, bgSrc: '', logo: true, attract: '', idleSecs: d.idleSecs || 60, buttons, pages, design: d.design };
  }
  const D = [
  { key: 'restaurant', label: 'Restaurant: order and menu', icon: '🍔', shape: 'portrait', blurb: 'A tall self-service menu: dishes by section with prices, today’s offer, allergens, and order on your phone.',
    name: 'Restaurant menu kiosk', title: 'Lumen Kitchen', subtitle: 'Touch to see our menu', bg: '#18181b', fg: '#ffffff', accent: '#ea580c', idleSecs: 45,
    design: { shape: 'portrait', theme: 'menu', style: 'list', columns: 0, hero: true, corners: 'soft', gap: 'normal', textPct: 100, iconPct: 110, font: 'condensed', align: 'center', clock: true, bg2: '#3f1d0b', footer: 'Ask our team about allergies · Free Wi-Fi: Lumen-Guest', homePos: 'bottom-center', motion: 'rise', idleWarn: true, reach: true },
    buttons: [
      I('Today’s offer: 2 burgers + 2 drinks', '🔥', 'Every day from 12:00 to 16:00', { price: '$19.90', text: 'Two Classic Smash burgers, two regular fries and two soft drinks of your choice.\nSave $6.50 against the menu prices.\nAvailable for dine-in and take-away.', qr: 'https://example.com/order?offer=duo', qrLabel: 'Scan to order on your phone' }),
      P('Burgers', '🍔', 'Grilled to order', 'Burgers', 'All burgers come with fries · plant-based patty on request', [
        I('Classic Smash', '🍔', 'Two patties, cheese, pickles', { price: '$11.50', text: 'Two smashed beef patties, aged cheddar, pickles, onions and our house sauce in a toasted brioche bun.\n\nContains: gluten, milk, egg, mustard.' }),
        I('Spicy Chicken', '🌶', 'Crispy, with jalapeños', { price: '$10.90', text: 'Buttermilk fried chicken, jalapeños, chipotle mayo and crunchy lettuce.\n\nContains: gluten, egg, milk.' }),
        I('Garden Veggie', '🥬', 'Plant-based', { price: '$10.50', text: 'Plant-based patty, avocado, tomato, rocket and vegan aioli.\n\nVegan. Contains: gluten, soy.' }),
        I('Mushroom Swiss', '🍄', 'Sautéed mushrooms', { price: '$12.20', text: 'Beef patty, sautéed mushrooms, Swiss cheese and truffle mayo.\n\nContains: gluten, milk, egg.' })]),
      P('Pizza', '🍕', 'Stone-baked', 'Pizza', 'Stone-baked · 30 cm · gluten-free base +$2', [
        I('Margherita', '🍅', 'Tomato, mozzarella, basil', { price: '$9.90', text: 'San Marzano tomato, fior di latte mozzarella, fresh basil and olive oil.\n\nVegetarian. Contains: gluten, milk.' }),
        I('Pepperoni', '🍕', 'The favourite', { price: '$12.50', text: 'Tomato, mozzarella and double pepperoni.\n\nContains: gluten, milk.' }),
        I('Four Cheese', '🧀', 'Mozzarella, gorgonzola, parmesan, goat', { price: '$13.20', text: 'A white pizza with four cheeses and a drizzle of honey.\n\nVegetarian. Contains: gluten, milk.' })]),
      P('Drinks', '🥤', 'Cold and hot', 'Drinks', 'Free refills on soft drinks', [
        I('Fresh lemonade', '🍋', 'Mint or classic', { price: '$3.90', text: 'Squeezed every morning. Ask for mint or ginger.' }),
        I('Iced latte', '🧋', 'With oat milk on request', { price: '$4.50', text: 'Double espresso over ice with milk. Oat or almond milk at no extra cost.' }),
        I('Soft drinks', '🥤', 'Free refills', { price: '$2.50', text: 'Cola, cola zero, orange or lemon-lime. Free refills while you dine in.' }),
        I('Mango smoothie', '🥭', 'No added sugar', { price: '$5.20', text: 'Mango, banana and yoghurt. Vegan with coconut yoghurt.' })]),
      P('Desserts', '🍨', 'Something sweet', 'Desserts', '', [
        I('Chocolate lava cake', '🍫', 'Warm, with ice cream', { price: '$6.50', text: 'Baked to order (8 minutes), served with vanilla ice cream.\n\nContains: gluten, milk, egg.' }),
        I('Cheesecake', '🍰', 'New York style', { price: '$5.90', text: 'Baked vanilla cheesecake with berry compote.\n\nContains: gluten, milk, egg.' })]),
      I('Allergens and nutrition', '⚠', 'What is in our food', { text: 'Every dish lists its allergens on its card.\nOur kitchen handles gluten, milk, egg, nuts, soy, mustard and sesame, so we cannot rule out traces.\nPlease tell our team about any allergy before you order.', qr: 'https://example.com/allergens', qrLabel: 'The full allergen table on your phone' }),
      I('Order on your phone', '📱', 'Skip the queue', { text: 'Scan the code, choose your table number and pay on your phone.\nWe bring your order to your table.', qr: 'https://example.com/order', qrLabel: 'Scan to order' })] },
  { key: 'mall', label: 'Shopping mall: directory', icon: '🛍', shape: 'portrait', blurb: 'Find a shop by floor, the food court, cinema, parking and taxis, today’s offers and the help desk.',
    name: 'Mall directory kiosk', title: 'Marina Mall', subtitle: 'Where would you like to go?', bg: '#f1f5f9', fg: '#0f172a', accent: '#125aa7', idleSecs: 60,
    design: { shape: 'portrait', theme: 'clean', style: 'card', columns: 2, hero: false, corners: 'soft', gap: 'normal', textPct: 100, iconPct: 120, font: 'system', align: 'center', clock: true, bg2: '', footer: 'You are here: Ground floor, main entrance · Open daily 10:00–22:00', homePos: 'bottom-center', motion: 'rise', idleWarn: true, reach: true },
    buttons: [
      P('Shops by floor', '🏬', '120 shops on 3 floors', 'Shops by floor', 'Choose a floor', [
        P('Ground floor', '0️⃣', 'Fashion and beauty', 'Ground floor', 'Fashion, beauty and the supermarket', [
          I('FreshMart supermarket', '🛒', 'Groceries, open 08:00–24:00', { where: 'Ground floor · east wing, next to the car park lifts', text: 'Fresh food, bakery, pharmacy corner and home delivery.\nOpen every day from 08:00 to midnight.' }),
          I('Urban Style', '👗', 'Fashion for women and men', { where: 'Ground floor · G-14, opposite the fountain', text: 'The new season’s collection is in store. Members get 10% off.' }),
          I('Glow Beauty', '💄', 'Make-up and skincare', { where: 'Ground floor · G-22', text: 'Free skin consultation with our experts, every day 16:00–20:00.' })]),
        P('Level 1', '1️⃣', 'Electronics and home', 'Level 1', 'Electronics, home and kids', [
          I('TechZone', '💻', 'Phones, laptops, TVs', { where: 'Level 1 · 1-05, above the main entrance', text: 'Phones, laptops, smart TVs and gaming.\nTrade in your old phone and save up to 40%.' }),
          I('Home & Living', '🛋', 'Furniture and decor', { where: 'Level 1 · 1-18, west wing', text: 'Furniture, lighting and decor. Free delivery in the city on orders over $300.' }),
          I('Toy Planet', '🧸', 'Toys and games', { where: 'Level 1 · 1-30, next to the kids’ play area', text: 'Toys for every age, with a play corner where children can try them.' })]),
        P('Level 2', '2️⃣', 'Food court, cinema, fun', 'Level 2', 'Food court, cinema and family fun', [
          I('Cinema (8 screens)', '🎬', 'Today’s films', { where: 'Level 2 · north end, take the glass lifts', text: 'Eight screens including one IMAX.\nTickets at the box office or on your phone.', qr: 'https://example.com/cinema', qrLabel: 'Today’s films and tickets' }),
          I('FunCity', '🎳', 'Bowling and arcade', { where: 'Level 2 · 2-40', text: 'Ten bowling lanes, arcade games and a party room for birthdays.' })])]),
      P('Food court', '🍽', '18 restaurants and cafés', 'Food court', 'Level 2 · seats for 900', [
        I('Burgers and grills', '🍔', '4 restaurants', { where: 'Level 2 · food court, north side', text: 'Smash burgers, grilled chicken, steaks and wraps.' }),
        I('Asian', '🍜', 'Noodles, sushi, curry', { where: 'Level 2 · food court, east side', text: 'Ramen, sushi, Thai curries and dim sum.' }),
        I('Coffee and desserts', '☕', 'Cafés and ice cream', { where: 'Level 2 · food court, terrace', text: 'Specialty coffee, fresh pastries, gelato and waffles.' })]),
      I('Today’s offers', '🏷', 'Up to 50% off', { text: 'Urban Style: 30% off the winter collection.\nTechZone: free earbuds with any phone over $499.\nFreshMart: buy 2, get 1 free on all juices.\nCinema: tickets $7 before 14:00.', qr: 'https://example.com/mall-offers', qrLabel: 'All offers on your phone' }),
      I('Parking and taxis', '🚗', 'Pay, find your car, taxi rank', { where: 'Car park levels P1–P3 · taxi rank at the main entrance', text: 'The first 3 hours are free with any purchase.\nPay at the machines next to every lift or on your phone.\nTaxis wait at the main entrance; ride-hailing pick-up is at Gate 3.', qr: 'https://example.com/parking', qrLabel: 'Pay for parking' }),
      I('Toilets and prayer rooms', '🚻', 'Every floor', { where: 'Every floor · next to the lifts, follow the green signs', text: 'Toilets, baby changing rooms and accessible toilets are next to the lifts on every floor.\nPrayer rooms for men and women are on Level 1, west wing.' }),
      I('Help desk and lost items', '🛈', 'We are happy to help', { where: 'Ground floor · next to the main entrance', text: 'Wheelchairs and strollers to borrow, lost and found, gift cards and tourist refunds.\nCall us on 800 1234.' })] },
  { key: 'hotel', label: 'Hotel lobby: guest services', icon: '🏨', shape: 'landscape', blurb: 'Restaurants and bars, spa and pool, room service, local sights, Wi-Fi with a QR code, and check-out.',
    name: 'Hotel lobby kiosk', title: 'Welcome to The Lumen Hotel', subtitle: 'Guest services · touch to explore', bg: '#1c1917', fg: '#fef3c7', accent: '#b45309', idleSecs: 90,
    design: { shape: 'landscape', theme: 'hotel', style: 'glass', columns: 4, hero: false, corners: 'soft', gap: 'normal', textPct: 100, iconPct: 110, font: 'serif', align: 'left', clock: true, bg2: '#57290e', footer: 'Reception is open 24 hours · dial 0 from your room', homePos: 'bottom-right', motion: 'fade', idleWarn: true },
    buttons: [
      P('Restaurants and bars', '🍷', '3 restaurants, 2 bars', 'Restaurants and bars', 'Book a table at reception or on your phone', [
        I('Saffron (all day)', '🍛', 'Breakfast 06:30–10:30', { where: 'Ground floor, by the garden', text: 'Breakfast buffet 06:30–10:30.\nLunch and dinner à la carte 12:00–23:00.' }),
        I('Sea Grill', '🦞', 'Seafood, dinner only', { where: 'Pool level, by the beach', text: 'Fresh seafood and steaks with a view of the sea.\nDinner 18:30–23:30. Smart casual dress.', qr: 'https://example.com/book/seagrill', qrLabel: 'Book a table' }),
        I('Sky Lounge', '🍸', 'Rooftop bar', { where: '24th floor', text: 'Cocktails and light bites with the best view in the city.\nOpen 17:00–02:00. Live music Thursday to Saturday.' })]),
      I('Spa, pool and gym', '💆', 'Open 06:00–22:00', { where: 'Level 3 · lifts by reception', text: 'Indoor pool, sauna and steam room, open 06:00–22:00.\nThe gym is open 24 hours with your room key.\nSpa treatments: book at least 2 hours ahead.', qr: 'https://example.com/spa', qrLabel: 'See treatments and book' }),
      I('Room service', '🛎', '24 hours', { text: 'Order from your room’s TV, or dial 22.\nThe night menu is served from 23:00 to 06:30.', qr: 'https://example.com/room-service', qrLabel: 'The menu on your phone' }),
      I('Wi-Fi', '📶', 'Free for guests', { text: 'Network: Lumen-Guest\nPassword: welcome2026\nScan the code to connect at once.', qr: 'WIFI:T:WPA;S:Lumen-Guest;P:welcome2026;;', qrLabel: 'Scan to connect' }),
      P('Explore the city', '🗺', 'Sights, tours, shopping', 'Explore the city', 'Tours can be booked at the concierge desk', [
        I('Old town walking tour', '🏛', 'Daily at 09:00', { price: '$25 per person', text: 'Three hours with a local guide through the old markets, the fort and the museum. Leaves from the lobby.' }),
        I('Desert safari', '🐪', 'Afternoon and evening', { price: '$65 per person', text: 'Dune drive, camel ride, sunset and dinner under the stars. Pick-up at 15:00.' }),
        I('Marina Mall', '🛍', '10 minutes by taxi', { text: '120 shops, a cinema and a food court. The hotel shuttle leaves every hour from 10:00.' })]),
      I('Check-out and airport', '✈', 'Check-out by 12:00', { text: 'Check-out is at 12:00. Late check-out until 16:00 on request.\nThe airport shuttle leaves every 2 hours from 05:00; book at reception.', qr: 'https://example.com/express-checkout', qrLabel: 'Express check-out' }),
      I('Events today', '📅', 'Meetings and weddings', { text: 'Ballroom A · Global Tech Summit · 09:00–17:00\nBoardroom 2 · Board meeting · 10:00–12:00\nGarden terrace · Wedding reception · from 19:00' }),
      I('Call reception', '☎', 'Dial 0 from your room', { text: 'Reception is open 24 hours. From your room, dial 0.\nFrom outside: +1 555 0100.' })] },
  { key: 'hospital', label: 'Hospital or clinic: wayfinding', icon: '🏥', shape: 'portrait', blurb: 'Find a department, meet the doctors, visiting hours, book an appointment by QR, pharmacy and emergency.',
    name: 'Hospital wayfinding kiosk', title: 'City Care Hospital', subtitle: 'How can we help you today?', bg: '#ecfdf5', fg: '#064e3b', accent: '#059669', idleSecs: 60,
    design: { shape: 'portrait', theme: 'fresh', style: 'tile', columns: 2, hero: true, corners: 'round', gap: 'normal', textPct: 105, iconPct: 120, font: 'rounded', align: 'center', clock: true, bg2: '#d1fae5', footer: 'In an emergency, go straight to the Emergency department, open 24 hours', homePos: 'bottom-center', motion: 'rise', idleWarn: true, reach: true },
    buttons: [
      I('Emergency (24 hours)', '🚑', 'Follow the red line on the floor', { where: 'Ground floor · east entrance · follow the red line', text: 'Open 24 hours, every day.\nIf someone’s life is in danger, call the emergency number now.' }),
      P('Find a department', '🧭', 'Where to go', 'Find a department', 'Follow the coloured lines on the floor', [
        I('Radiology (X-ray, MRI, CT)', '🩻', 'Blue line', { where: 'Ground floor · west wing · blue line', text: 'Bring your doctor’s request and arrive 15 minutes early. MRI: no metal objects.' }),
        I('Laboratory and blood tests', '🧪', 'Yellow line', { where: 'Ground floor · next to the pharmacy · yellow line', text: 'Open 07:00–20:00. Fasting tests are done before 10:00. Take a number at the entrance.' }),
        I('Children’s clinic', '🧸', 'Paediatrics', { where: 'Level 1 · green line', text: 'Appointments 08:00–20:00. A play area is next to the waiting room.' }),
        I('Heart centre', '❤', 'Cardiology', { where: 'Level 2 · red lifts', text: 'ECG, stress tests and consultations. Appointments only.' }),
        I('Women’s health', '🤰', 'Obstetrics and gynaecology', { where: 'Level 3 · purple line', text: 'Antenatal clinic every weekday 08:00–16:00.' })]),
      P('Our doctors', '👩‍⚕', 'Find a specialist', 'Our doctors', 'Book with any doctor at the front desk or by QR code', [
        I('Dr Sara Khan', '👩‍⚕', 'Cardiologist', { where: 'Heart centre · Level 2 · room 214', text: '15 years’ experience. Clinics Sunday to Thursday, 09:00–13:00.\nLanguages: English, Arabic, Urdu.', qr: 'https://example.com/book/dr-khan', qrLabel: 'Book with Dr Khan' }),
        I('Dr James Wilson', '👨‍⚕', 'Paediatrician', { where: 'Children’s clinic · Level 1 · room 108', text: 'Clinics every weekday, 14:00–20:00.\nLanguages: English, French.', qr: 'https://example.com/book/dr-wilson', qrLabel: 'Book with Dr Wilson' }),
        I('Dr Priya Nair', '👩‍⚕', 'Gynaecologist', { where: 'Women’s health · Level 3 · room 305', text: 'Clinics Monday to Saturday, 08:00–14:00.\nLanguages: English, Hindi, Malayalam.', qr: 'https://example.com/book/dr-nair', qrLabel: 'Book with Dr Nair' })]),
      I('Book an appointment', '📅', 'On your phone', { text: 'Choose the doctor, the day and the time on your phone. You get a reminder the day before.', qr: 'https://example.com/appointments', qrLabel: 'Scan to book' }),
      I('Visiting hours', '🕐', '10:00–13:00, 16:00–21:00', { text: 'Wards: 10:00–13:00 and 16:00–21:00.\nIntensive care: two visitors at a time, 17:00–19:00.\nChildren under 12 visit with an adult.' }),
      I('Pharmacy', '💊', 'Open 24 hours', { where: 'Ground floor · next to the main entrance', text: 'Bring your prescription. Take a number from the machine at the door.' }),
      I('Café and prayer room', '☕', 'Ground floor', { where: 'Ground floor · garden side', text: 'The café is open 07:00–22:00. The prayer room is next to the café.' })] },
  { key: 'showroom', label: 'Showroom: product catalogue', icon: '📺', shape: 'landscape', blurb: 'Browse displays, video walls and LED, see prices and offers, book a demo or a finance plan by QR.',
    name: 'Showroom catalogue kiosk', title: 'Display Showroom', subtitle: 'Touch to browse our products', bg: '#0f172a', fg: '#ffffff', accent: '#2563eb', idleSecs: 75,
    design: { shape: 'landscape', theme: 'midnight', style: 'tile', columns: 3, hero: false, corners: 'soft', gap: 'normal', textPct: 100, iconPct: 120, font: 'system', align: 'left', clock: false, bg2: '#1e3a8a', footer: 'Ask our team for a live demo · prices include installation', homePos: 'bottom-right', motion: 'pop', idleWarn: true },
    buttons: [
      P('Professional displays', '🖥', '43" to 98"', 'Professional displays', '24/7 rated, with a 3-year warranty', [
        I('55" 4K signage display', '🖥', '500 nits, 24/7', { price: 'From $899', text: '4K UHD, 500 nits, rated for 24/7 use, built-in media player, portrait or landscape.' }),
        I('75" 4K signage display', '🖥', '700 nits, slim bezel', { price: 'From $1,890', text: '4K UHD, 700 nits, slim bezel, built-in scheduling, remote monitoring.' }),
        I('86" interactive board', '👆', 'Touch, for meeting rooms', { price: 'From $3,450', text: '20-point touch, wireless sharing, whiteboard and video calls built in.' })]),
      P('Video walls and LED', '🧱', 'Walls of any size', 'Video walls and LED', 'Designed and installed by our team', [
        I('LCD video wall 3×3', '🧱', '55" panels, 0.88 mm bezel', { price: 'From $14,900', text: 'Nine 55" panels with a 0.88 mm seam, video wall controller and mounts included.' }),
        I('Indoor LED wall', '✨', 'P1.9 fine pitch', { price: 'From $1,200 per m²', text: 'Seamless, bright and any size or shape. Ideal for lobbies, stages and control rooms.', qr: 'https://example.com/led-quote', qrLabel: 'Get a quote' }),
        I('Video wall controller', '🎛', 'Up to 36 screens', { text: 'Show any picture across any number of screens, with live inputs, layouts and remote control.' })]),
      I('Kiosks and totems', '🪧', 'Touch and floor standing', { price: 'From $2,190', text: '43" and 55" touch kiosks and double-sided totems for malls, airports and hospitals.' }),
      I('This month’s offers', '🏷', 'Save up to 20%', { text: 'Buy 4 displays and get 20% off.\nFree content management software for the first year.\nFree site survey and installation in the city.' }),
      I('Finance plans', '💳', '0% for 12 months', { text: 'Spread the cost over 12 months at 0%, or lease from $49 per month per screen.', qr: 'https://example.com/finance', qrLabel: 'Check your plan' }),
      I('Book a demo', '📆', 'At our showroom or online', { text: 'See the products working with your own content. Choose a time that suits you.', qr: 'https://example.com/book-demo', qrLabel: 'Scan to book a demo' })] }];
  window.HS_KIOSK_DEMOS = D.map(d => ({ key: d.key, label: d.label, icon: d.icon, shape: d.shape, blurb: d.blurb, make: () => build(d) }));
})();
