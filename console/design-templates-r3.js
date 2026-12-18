// 18 Dec 2026 (Sign Pro R3, competitor plan row 5): 100 more ready-made slides (150 in total), in ten new shapes and
// for more kinds of place: gyms, salons, pharmacies, banks, property, transport, offices, schools, events, places of
// worship, car showrooms, jewellers, electronics, solar, government offices and safety. In English (the Private AI
// translate button makes the other languages). Like the others they take the brand kit's colours and font.
(function () {
  if (!window.HSDesign || !HSDesign.templates) return;
  const prev = HSDesign.templates;
  Object.assign(HSDesign.CATS = HSDesign.CATS || {}, { fitness: 'Gym & salon', finance: 'Bank & finance', property: 'Property', travel: 'Transport', events: 'Events', faith: 'Worship', auto: 'Showroom', energy: 'Solar & energy', public: 'Government', safety: 'Safety' });
  let n = 0; const id = () => 'q' + (++n).toString(36) + Math.random().toString(36).slice(2, 6);
  const T = o => Object.assign({ id: id(), x: 0, y: 0, w: 50, h: 10, radius: 0, opacity: 100, font: 'brand' }, o);
  const tx = (text, x, y, w, h, size, weight, color, more) => T(Object.assign({ type: 'text', text, x, y, w, h, size, weight, color }, more || {}));

  const P = {
    // A coloured panel with the words, a picture beside it.
    split: (t, [P0, S, A, K, L]) => ({ bg: K, els: [
      T({ type: 'shape', x: 0, y: 0, w: 46, h: 100, fill: P0 }),
      tx(t[0], 6, 12, 36, 7, 3.8, 700, A),
      tx(t[1], 6, 21, 37, 34, 9, 800, L),
      tx(t[2], 6, 57, 36, 18, 4, 400, L, { valign: 'top' }),
      tx(t[3], 6, 80, 24, 9, 3.6, 700, K, { fill: A, radius: 5, align: 'center' }),
      T({ type: 'image', x: 46, y: 0, w: 54, h: 100 }),
      T({ type: 'logo', x: 85, y: 5, w: 11, h: 12 })] }),
    // A picture on the whole slide with a band of words at the bottom.
    banner: (t, [P0, S, A, K, L]) => ({ bg: K, els: [
      T({ type: 'image', x: 0, y: 0, w: 100, h: 100 }),
      T({ type: 'shape', x: 0, y: 64, w: 100, h: 36, fill: K, opacity: 82 }),
      T({ type: 'shape', x: 5, y: 70, w: 0.8, h: 24, fill: A }),
      tx(t[0], 8, 68, 70, 15, 7.5, 800, L),
      tx(t[1], 8, 83, 70, 11, 4.2, 400, L),
      T({ type: 'logo', x: 84, y: 72, w: 11, h: 20 })] }),
    // Three big numbers with labels.
    stats: (t, [P0, S, A, K, L]) => ({ bg: P0, els: [
      tx(t[0], 5, 7, 75, 13, 7.5, 800, L),
      T({ type: 'logo', x: 84, y: 6, w: 11, h: 13 }),
      ...[0, 1, 2].flatMap(i => [
        T({ type: 'shape', x: 5 + i * 31, y: 28, w: 28, h: 50, fill: K, radius: 4, opacity: 70 }),
        tx(t[1 + i * 2], 6 + i * 31, 33, 26, 22, 12, 800, A, { align: 'center' }),
        tx(t[2 + i * 2], 7 + i * 31, 57, 24, 16, 4, 500, L, { align: 'center', valign: 'top' })]),
      tx(t[7], 5, 85, 90, 8, 3.4, 400, L)] }),
    // A quote with who said it.
    quote: (t, [P0, S, A, K, L]) => ({ bg: K, els: [
      tx('“', 6, 2, 16, 30, 26, 800, A),
      tx(t[0], 12, 22, 76, 40, 7, 700, L, { valign: 'top' }),
      T({ type: 'shape', x: 12, y: 68, w: 8, h: 0.8, fill: A }),
      tx(t[1], 12, 72, 60, 8, 4.6, 700, L),
      tx(t[2], 12, 80, 60, 7, 3.6, 400, S),
      T({ type: 'logo', x: 84, y: 78, w: 11, h: 14 })] }),
    // A title and a timetable (time on the right).
    agenda: (t, [P0, S, A, K, L]) => ({ bg: L, els: [
      T({ type: 'shape', x: 0, y: 0, w: 100, h: 20, fill: P0 }),
      tx(t[0], 5, 3, 72, 14, 7.2, 800, L),
      T({ type: 'logo', x: 85, y: 3, w: 10, h: 14 }),
      T({ type: 'prices', x: 6, y: 26, w: 88, h: 66, size: 4.8, color: K, accent: P0, rows: [1, 3, 5, 7].map(i => ({ name: t[i + 1], price: t[i], note: '' })) })] }),
    // Four tiles under a title.
    grid4: (t, [P0, S, A, K, L]) => ({ bg: K, els: [
      tx(t[0], 5, 5, 75, 12, 7, 800, L),
      T({ type: 'logo', x: 85, y: 4, w: 10, h: 13 }),
      ...[0, 1, 2, 3].flatMap(i => { const x = 5 + (i % 2) * 46, y = 22 + Math.floor(i / 2) * 38; return [
        T({ type: 'shape', x, y, w: 44, h: 35, fill: i % 3 === 0 ? P0 : S, radius: 3 }),
        tx(t[1 + i * 2], x + 3, y + 4, 38, 10, 5, 800, A),
        tx(t[2 + i * 2], x + 3, y + 15, 38, 17, 3.7, 400, L, { valign: 'top' })]; })] }),
    // Three numbered steps.
    steps: (t, [P0, S, A, K, L]) => ({ bg: P0, els: [
      tx(t[0], 5, 7, 76, 13, 7.5, 800, L),
      T({ type: 'logo', x: 85, y: 6, w: 10, h: 13 }),
      ...[0, 1, 2].flatMap(i => [
        T({ type: 'shape', x: 6 + i * 31, y: 30, w: 8, h: 14, fill: A, radius: 50 }),
        tx(String(i + 1), 6 + i * 31, 30, 8, 14, 6, 800, K, { align: 'center' }),
        tx(t[1 + i], 6 + i * 31, 48, 26, 30, 4.6, 600, L, { valign: 'top' })]),
      tx(t[4], 5, 85, 90, 9, 3.8, 700, K, { fill: L, radius: 4, align: 'center' })] }),
    // A date card for an event.
    date: (t, [P0, S, A, K, L]) => ({ bg: K, els: [
      T({ type: 'shape', x: 6, y: 16, w: 24, h: 66, fill: P0, radius: 4 }),
      tx(t[1], 6, 22, 24, 34, 18, 800, L, { align: 'center' }),
      tx(t[2], 6, 58, 24, 12, 5.2, 700, A, { align: 'center' }),
      tx(t[0], 36, 16, 56, 8, 4, 700, A),
      tx(t[3], 36, 26, 58, 30, 8.5, 800, L),
      tx(t[4], 36, 58, 58, 22, 4.2, 400, L, { valign: 'top' }),
      T({ type: 'logo', x: 84, y: 84, w: 11, h: 11 })] }),
    // Portrait: a title on top, a picture in the middle, the details below.
    tall: (t, [P0, S, A, K, L]) => ({ w: 1080, h: 1920, bg: P0, els: [
      T({ type: 'logo', x: 8, y: 3, w: 22, h: 7 }),
      tx(t[0], 8, 12, 84, 4, 3.4, 700, A),
      tx(t[1], 8, 16.5, 84, 13, 6.4, 800, L),
      T({ type: 'image', x: 8, y: 31, w: 84, h: 38, radius: 3 }),
      tx(t[2], 8, 71, 84, 15, 3, 400, L, { valign: 'top' }),
      tx(t[3], 8, 89, 84, 6, 3, 700, K, { fill: A, radius: 4, align: 'center' })] }),
    // A warning: striped edge, big title, what to do.
    warn: (t, [P0, S, A, K, L]) => ({ bg: '#111111', els: [
      T({ type: 'shape', x: 0, y: 0, w: 100, h: 7, fill: '#f6c400' }), T({ type: 'shape', x: 0, y: 93, w: 100, h: 7, fill: '#f6c400' }),
      tx('⚠', 5, 18, 16, 30, 16, 800, '#f6c400', { align: 'center' }),
      tx(t[0], 24, 16, 70, 8, 4.4, 800, '#f6c400'),
      tx(t[1], 24, 25, 70, 26, 9, 800, '#ffffff'),
      tx(t[2], 24, 54, 70, 32, 4.4, 400, '#ffffff', { valign: 'top' })] }),
  };

  // id, category, shape, texts.
  const L = [
    // ---------- split ----------
    ['gym-join', 'fitness', 'split', ['NEW YEAR, NEW YOU', 'Join this month, no joining fee', 'Personal trainer, cardio, weights and group classes from 5 am.', 'Ask at reception']],
    ['salon-bridal', 'fitness', 'split', ['BRIDAL STUDIO', 'Your day, your look', 'Make-up, hair and mehendi by our senior stylists. Trial sessions on request.', 'Book a trial']],
    ['bank-goldloan', 'finance', 'split', ['GOLD LOAN', 'Money in 30 minutes', 'Low interest, safe lockers and no hidden charges. Bring your ID and gold.', 'Talk to us']],
    ['flat-launch', 'property', 'split', ['NEW LAUNCH', '2 and 3 BHK apartments', 'Close to the metro, schools and the city centre. Site visits every day.', 'Book a visit']],
    ['ev-showroom', 'auto', 'split', ['TEST DRIVE TODAY', 'Electric, quiet, ready', 'Up to 450 km on a charge. Home charger fitted free this month.', 'Ask for a drive']],
    ['solar-rooftop', 'energy', 'split', ['ROOFTOP SOLAR', 'Cut your power bill', 'Government subsidy, easy EMI and 25-year panel warranty. Free site survey.', 'Get a quote']],
    ['jewel-wedding', 'retail', 'split', ['WEDDING COLLECTION', 'Crafted for your day', 'Necklaces, bangles and temple jewellery. Making charges from 3%.', 'Visit the counter']],
    ['phone-exchange', 'retail', 'split', ['EXCHANGE OFFER', 'Old phone, new phone', 'Get the best value for your old phone today, plus no-cost EMI.', 'Check your price']],
    ['pharmacy-health', 'health', 'split', ['FREE HEALTH CHECK', 'Sugar and BP in 5 minutes', 'Every Saturday at the pharmacy counter, with a pharmacist to explain.', 'No booking needed']],
    ['course-admission', 'school', 'split', ['ADMISSIONS OPEN', 'Courses that get jobs', 'Data, design, accounts and nursing. Placement help and evening batches.', 'Talk to a counsellor']],
    // ---------- banner ----------
    ['welcome-lobby', 'office', 'banner', ['Welcome to our office', 'Visitors please sign in at reception']],
    ['hotel-pool', 'hotel', 'banner', ['The pool is open', '6 am to 10 pm · towels at the pool deck']],
    ['spa-relax', 'fitness', 'banner', ['Relax at the spa', 'Massages, facials and steam · book at the front desk']],
    ['house-open', 'property', 'banner', ['Open house this Sunday', 'Model flat on show from 10 am to 5 pm']],
    ['car-new-model', 'auto', 'banner', ['The new model is here', 'Come in and see it first']],
    ['temple-festival', 'faith', 'banner', ['Annual festival', 'Join us for the celebrations all week']],
    ['bus-route', 'travel', 'banner', ['New city route', 'Every 15 minutes from the main stand to the airport']],
    ['resort-weekend', 'hotel', 'banner', ['Weekend getaway', 'Stay two nights, the third is on us']],
    ['coffee-morning', 'food', 'banner', ['Fresh coffee all day', 'Beans roasted every morning']],
    ['garden-centre', 'retail', 'banner', ['Plants for every home', 'Indoor, outdoor and balcony plants']],
    // ---------- stats ----------
    ['kpi-month', 'office', 'stats', ['This month in numbers', '1,240', 'orders shipped', '98%', 'on time', '4.8', 'customer rating', 'Thank you, team · figures to 30 November']],
    ['safety-days', 'safety', 'stats', ['Safety record', '312', 'days without an accident', '0', 'lost-time injuries', '1,850', 'safety talks attended', 'Safety is everyone\'s job']],
    ['solar-generated', 'energy', 'stats', ['Our solar plant today', '486 kWh', 'made today', '38 t', 'CO₂ saved this year', '₹2.4 L', 'saved on power bills', 'Live from the inverter dashboard']],
    ['bank-rates', 'finance', 'stats', ['Fixed deposit rates', '7.25%', '1 year', '7.50%', '2 years', '7.75%', 'senior citizens', 'Rates may change · ask at the counter']],
    ['school-results', 'school', 'stats', ['Board exam results', '100%', 'pass', '42', 'distinctions', '96.8%', 'school topper', 'Congratulations to the class of 2026']],
    ['hospital-care', 'health', 'stats', ['Caring for our city', '24×7', 'emergency', '120', 'beds', '35', 'specialists', 'Emergency number: 1800 000 000']],
    ['gym-challenge', 'fitness', 'stats', ['December step challenge', '2.1 M', 'steps by members', '87', 'taking part', '14', 'days left', 'Log your steps at the front desk']],
    ['property-sold', 'property', 'stats', ['Phase 1 update', '80%', 'sold', '18', 'floors built', 'Mar 2027', 'handover', 'A few flats left in Phase 1']],
    ['factory-output', 'office', 'stats', ['Line 2 today', '3,480', 'units', '1.2%', 'rejects', '94%', 'machine uptime', 'Target: 3,600 units a shift']],
    ['charity-drive', 'events', 'stats', ['Food drive', '1,500 kg', 'food collected', '320', 'families helped', '60', 'volunteers', 'Drop your gift at the main door']],
    // ---------- quote ----------
    ['quote-quality', 'office', 'quote', ['Quality means doing it right when no one is looking.', 'Henry Ford', 'Founder, Ford Motor Company']],
    ['quote-customer', 'retail', 'quote', ['Your most unhappy customers are your greatest source of learning.', 'Bill Gates', 'Co-founder, Microsoft']],
    ['quote-learning', 'school', 'quote', ['Education is the most powerful weapon which you can use to change the world.', 'Nelson Mandela', 'Former President of South Africa']],
    ['quote-health', 'health', 'quote', ['It is health that is real wealth and not pieces of gold and silver.', 'Mahatma Gandhi', '']],
    ['quote-fitness', 'fitness', 'quote', ['Take care of your body. It is the only place you have to live.', 'Jim Rohn', 'Author and speaker']],
    ['quote-safety', 'safety', 'quote', ['Safety is not an intellectual exercise to keep us in work. It is a matter of life and death.', 'Sir Brian Appleton', 'Piper Alpha inquiry']],
    ['quote-team', 'office', 'quote', ['Alone we can do so little; together we can do so much.', 'Helen Keller', 'Author']],
    ['quote-review', 'food', 'quote', ['The best biryani in town and the staff are lovely. We come every Friday.', 'Anita R.', 'Google review ★★★★★']],
    ['quote-guest', 'hotel', 'quote', ['Spotless rooms, a warm welcome and a view we will never forget.', 'The Mathews family', 'Guests from Dubai']],
    ['quote-energy', 'energy', 'quote', ['The sun does not send us an invoice.', 'Franz Alt', 'Journalist']],
    // ---------- agenda ----------
    ['conference-day', 'events', 'agenda', ['Conference · Day 1', '09:30', 'Registration and coffee', '10:00', 'Welcome and keynote', '11:30', 'Panel: the next five years', '13:00', 'Lunch']],
    ['training-day', 'office', 'agenda', ['Training today', '09:00', 'Safety induction · Room 2', '11:00', 'New ERP screens · Lab', '14:00', 'Customer service · Room 1', '16:00', 'Quiz and certificates']],
    ['church-services', 'faith', 'agenda', ['Sunday services', '07:00', 'Morning Mass (Malayalam)', '09:00', 'Holy Mass (English)', '11:00', 'Sunday school', '18:00', 'Evening prayer']],
    ['prayer-times', 'faith', 'agenda', ['Prayer times today', '05:12', 'Fajr', '12:28', 'Dhuhr', '15:46', 'Asr', '18:19', 'Maghrib']],
    ['gym-classes', 'fitness', 'agenda', ['Group classes today', '06:00', 'Spin', '07:30', 'Yoga', '18:00', 'HIIT', '19:30', 'Zumba']],
    ['clinic-opd', 'health', 'agenda', ['OPD timings', '08:00', 'General medicine', '10:00', 'Children', '14:00', 'Skin and hair', '17:00', 'Bones and joints']],
    ['bus-departures', 'travel', 'agenda', ['Next departures', '10:15', 'Kochi · Bay 3', '10:30', 'Thrissur · Bay 1', '10:45', 'Kottayam · Bay 5', '11:00', 'Airport · Bay 2']],
    ['school-exams', 'school', 'agenda', ['Exam timetable', 'Mon', 'Mathematics', 'Tue', 'Physics', 'Wed', 'English', 'Thu', 'Computer science']],
    ['wedding-schedule', 'events', 'agenda', ['Wedding day', '10:30', 'Ceremony · Main hall', '12:30', 'Lunch · Garden', '18:00', 'Reception', '20:00', 'Dinner and music']],
    ['canteen-week', 'food', 'agenda', ['Canteen this week', 'Mon', 'Veg biryani', 'Tue', 'Fish curry meals', 'Wed', 'Chapati and paneer', 'Thu', 'Chicken fried rice']],
    // ---------- grid4 ----------
    ['bank-services', 'finance', 'grid4', ['How can we help?', 'Accounts', 'Savings, current and salary accounts in 15 minutes.', 'Loans', 'Home, car, gold and education loans.', 'Cards', 'Debit and credit cards with rewards.', 'Insurance', 'Life, health and vehicle cover.']],
    ['hotel-facilities', 'hotel', 'grid4', ['At your service', 'Restaurant', 'Breakfast 7–10 · dinner 7–11.', 'Pool', 'Open 6 am to 10 pm.', 'Gym', 'Open all day, level 2.', 'Wi-Fi', 'Network: Guest · ask for the password.']],
    ['salon-menu', 'fitness', 'grid4', ['Our services', 'Hair', 'Cut, colour and spa from ₹300.', 'Skin', 'Facials and clean-ups from ₹600.', 'Nails', 'Manicure and pedicure from ₹400.', 'Bridal', 'Packages from ₹8,000.']],
    ['office-floor', 'office', 'grid4', ['On this floor', 'Sales', 'Left wing, desks 1 to 40.', 'Finance', 'Right wing, past the lifts.', 'Meeting rooms', 'Rooms 3A to 3F.', 'Café', 'Straight ahead, open till 6 pm.']],
    ['service-centre', 'auto', 'grid4', ['Service centre', 'Express service', 'In and out in 90 minutes.', 'Body shop', 'Dents, paint and insurance claims.', 'Pick-up', 'We collect and drop your car.', 'Lounge', 'Coffee and Wi-Fi while you wait.']],
    ['solar-why', 'energy', 'grid4', ['Why go solar?', 'Save', 'Up to 90% off your power bill.', 'Subsidy', 'Government help on home systems.', 'Easy EMI', 'Pay monthly from your savings.', 'Clean', 'No smoke, no noise.']],
    ['govt-counters', 'public', 'grid4', ['Which counter?', 'Counter 1–2', 'New applications.', 'Counter 3', 'Certificates and copies.', 'Counter 4', 'Payments and fees.', 'Help desk', 'Forms and questions.']],
    ['school-clubs', 'school', 'grid4', ['Join a club', 'Robotics', 'Tuesdays, lab 2.', 'Music', 'Wednesdays, hall.', 'Sports', 'Every evening, ground.', 'Eco club', 'Fridays, garden.']],
    ['mall-floors', 'mall', 'grid4', ['Mall guide', 'Ground', 'Hypermarket and pharmacy.', 'Level 1', 'Fashion and footwear.', 'Level 2', 'Electronics and kids.', 'Level 3', 'Food court and cinema.']],
    ['property-amenities', 'property', 'grid4', ['Life at the towers', 'Pool', 'Rooftop infinity pool.', 'Gym', 'Fully equipped, 24×7.', 'Kids', 'Play area and crèche.', 'Security', 'CCTV and guards all day.']],
    // ---------- steps ----------
    ['qr-order', 'food', 'steps', ['Order from your table', 'Scan the QR code on your table', 'Choose your food and pay', 'We bring it to you', 'No waiting at the counter']],
    ['visitor-steps', 'office', 'steps', ['Visitors: welcome', 'Show your ID at reception', 'Get your visitor badge', 'Wait for your host in the lounge', 'Please wear your badge at all times']],
    ['token-steps', 'public', 'steps', ['How to get served', 'Take a token at the machine', 'Wait for your number on the screen', 'Go to the counter shown', 'Keep your documents ready']],
    ['loan-steps', 'finance', 'steps', ['Home loan in 3 steps', 'Share your documents', 'We check and approve in 48 hours', 'Money paid to the builder', 'Ask for the document list']],
    ['solar-steps', 'energy', 'steps', ['Going solar is simple', 'Free site survey on your roof', 'Fitted in 2 days by our team', 'We handle the net-meter papers', 'Call us or scan to book']],
    ['checkin-steps', 'hotel', 'steps', ['Express check-in', 'Scan the code with your phone', 'Fill your details and ID', 'Collect your key at the desk', 'Check-in from 2 pm']],
    ['handwash', 'health', 'steps', ['Wash your hands', 'Wet and soap your hands', 'Rub for 20 seconds, between fingers too', 'Rinse and dry with a clean towel', 'Clean hands save lives']],
    ['recycle', 'safety', 'steps', ['Sort your waste', 'Paper and card: blue bin', 'Plastic and cans: yellow bin', 'Food waste: green bin', 'Thank you for keeping our city clean']],
    ['service-booking', 'auto', 'steps', ['Book your service', 'Scan the code or call us', 'Choose a day and time', 'Drop your car or we pick it up', 'Free wash with every service']],
    ['admission-steps', 'school', 'steps', ['How to apply', 'Fill the form online', 'Come for the entrance test', 'Pay the fee and get your ID', 'Last date: 31 March']],
    // ---------- date ----------
    ['event-concert', 'events', 'date', ['LIVE MUSIC', '24', 'DEC', 'Christmas Eve concert', 'Carols, a live band and food stalls on the lawn from 6 pm. Entry free.']],
    ['event-blood', 'health', 'date', ['GIVE BLOOD', '10', 'JAN', 'Blood donation camp', 'In the hospital hall from 9 am to 3 pm. Eat well before you come.']],
    ['event-townhall', 'office', 'date', ['ALL HANDS', '05', 'JAN', 'Town hall with the CEO', 'Plans for 2027, awards and Q&A. Main hall at 4 pm, tea after.']],
    ['event-sports', 'school', 'date', ['SPORTS DAY', '18', 'JAN', 'Annual sports meet', 'March past at 8 am. Parents welcome. Bring water and a cap.']],
    ['event-expo', 'property', 'date', ['PROPERTY EXPO', '25', 'JAN', 'Home buyers\' expo', 'Over 40 builders under one roof, with spot offers and bank desks.']],
    ['event-onam', 'faith', 'date', ['FESTIVAL', '15', 'SEP', 'Onam celebrations', 'Pookalam, games and sadya for everyone from 10 am.']],
    ['event-launch', 'auto', 'date', ['LAUNCH', '02', 'FEB', 'Unveiling the new SUV', 'Be the first to see it. Test drives and launch offers all day.']],
    ['event-sale', 'mall', 'date', ['MEGA SALE', '26', 'JAN', 'Republic Day sale', 'Up to 70% off across 120 stores. Three days only.']],
    ['event-workshop', 'energy', 'date', ['WORKSHOP', '12', 'FEB', 'Solar for your home', 'Learn about subsidy, net metering and savings. Free entry, tea served.']],
    ['event-gram-sabha', 'public', 'date', ['PUBLIC MEETING', '20', 'JAN', 'Ward meeting', 'Roads, water and the new park. Community hall at 10 am.']],
    // ---------- tall (portrait) ----------
    ['p-gym-offer', 'fitness', 'tall', ['THIS MONTH', '3 months for the price of 2', 'Cardio, weights, steam and a free diet plan. Offer ends on the 31st.', 'Join at reception']],
    ['p-pharmacy', 'health', 'tall', ['PHARMACY', '15% off on all medicines', 'For senior citizens, every day. Show your ID at billing.', 'Open 24 hours']],
    ['p-hotel-dinner', 'hotel', 'tall', ['TONIGHT', 'Seafood dinner by the pool', 'Live grill, desserts and music from 7 pm. Book a table at the desk.', 'Reserve now']],
    ['p-jewel', 'retail', 'tall', ['GOLD RATE TODAY', '22 ct · ₹6,850 a gram', 'Light-weight daily wear from 2 grams. Free cleaning of your old jewellery.', 'Visit us today']],
    ['p-property', 'property', 'tall', ['READY TO MOVE', '3 BHK villas', 'Private garden, two car parks and a clubhouse. 10 minutes from the airport.', 'Site visit today']],
    ['p-electronics', 'retail', 'tall', ['BIG SCREEN SALE', '55" 4K TV from ₹34,990', 'Free wall mount and fitting. No-cost EMI on all cards.', 'Ask our staff']],
    ['p-bank-app', 'finance', 'tall', ['MOBILE BANKING', 'Your bank in your pocket', 'Pay bills, open deposits and block your card, any time. Scan to download.', 'Download the app']],
    ['p-airport', 'travel', 'tall', ['AIRPORT SHUTTLE', 'Every 30 minutes', 'From the hotel gate to the terminal, 5 am to 11 pm. Free for guests.', 'Ask the concierge']],
    ['p-library', 'school', 'tall', ['LIBRARY', 'New books this week', 'Fiction, careers and competitive exams. Borrow up to 3 books for 2 weeks.', 'Open till 7 pm']],
    ['p-solar', 'energy', 'tall', ['GO SOLAR', '3 kW from ₹1.4 lakh', 'After subsidy. Saves up to ₹3,000 a month on your power bill.', 'Free site survey']],
    // ---------- warn ----------
    ['warn-ppe', 'safety', 'warn', ['SAFETY GEAR', 'Helmet, shoes and vest here', 'You must wear safety gear past this point. Ask the supervisor if you need any.']],
    ['warn-wetfloor', 'safety', 'warn', ['CAUTION', 'Wet floor', 'Cleaning in progress. Please use the other side and walk slowly.']],
    ['warn-fire-exit', 'safety', 'warn', ['FIRE EXIT', 'Keep this door clear', 'Do not block or lock. In a fire, leave by the nearest exit and go to the assembly point.']],
    ['warn-noentry', 'safety', 'warn', ['NO ENTRY', 'Authorised staff only', 'This area has moving machines. Visitors must be with a member of staff.']],
    ['warn-highvolt', 'energy', 'warn', ['DANGER', 'High voltage', 'Do not open the panel. Only licensed electricians may work here.']],
    ['warn-lift', 'safety', 'warn', ['NOTICE', 'Lift out of service', 'The lift is being serviced today from 2 to 5 pm. Please use the stairs or lift B.']],
    ['warn-smoking', 'public', 'warn', ['NO SMOKING', 'Smoking is not allowed', 'Smoking in public places is against the law and can be fined. Use the marked area outside.']],
    ['warn-cctv', 'public', 'warn', ['NOTICE', 'CCTV in use', 'This area is watched by cameras for your safety and security.']],
    ['warn-mask', 'health', 'warn', ['PLEASE NOTE', 'Masks in the wards', 'Wear a mask and clean your hands before you visit patients.']],
    ['warn-flood', 'public', 'warn', ['WEATHER ALERT', 'Heavy rain today', 'Avoid low roads and riverbanks. Keep your phone charged and follow official updates.']],
  ];

  function more(b) {
    b = Object.assign({}, HSDesign.BRAND0, b || {}); const cols = b.colors.concat(HSDesign.BRAND0.colors.slice(b.colors.length));
    return L.map(([key, cat, shape, t]) => {
      const d = Object.assign({ w: 1920, h: 1080, bgSrc: '', bgDim: 0 }, P[shape](t, cols));
      const name = shape === 'stats' || shape === 'agenda' || shape === 'grid4' || shape === 'steps' || shape === 'banner' ? t[0] : shape === 'quote' ? '“' + t[0].slice(0, 34) + (t[0].length > 34 ? '…' : '') + '”' : shape === 'date' ? t[3] + ' · ' + t[1] + ' ' + t[2] : t[1];
      return { id: 'x-' + key, cat, lang: 'en', name, d };
    });
  }
  HSDesign.templates = (b, lang) => lang ? prev(b, lang).concat(lang === 'en' ? more(b) : []) : prev(b);
  HSDesign.moreCount = (HSDesign.moreCount || 0) + L.length;
  HSDesign.r3Count = L.length;
  HSDesign.SHAPES = Object.assign(HSDesign.SHAPES || {}, P);
})();
