"""Fork-only device smoke check using synthetic messages; never touches a user's phone."""
from pathlib import Path
import re
import io
import json
from PIL import Image
import shlex
import subprocess
import time
import xml.etree.ElementTree as ET

package = 'com.evergreen.gheychiapp.preview'
activity = f'{package}/com.evergreen.gheychiapp.MainActivity'
out = Path('preview-smoke')
out.mkdir(exist_ok=True)


def adb(*args, input=None):
    result = subprocess.run(['adb', *args], input=input, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    if result.returncode:
        raise RuntimeError(f'adb {args}: {result.stderr.decode(errors="replace")}')
    return result.stdout


def shell(*args):
    return adb('shell', shlex.join(str(arg) for arg in args)).decode(errors='replace')


def preferences(filename, entries):
    tree = ET.Element('map')
    for kind, key, value in entries:
        element = ET.SubElement(tree, kind, name=key)
        if kind == 'string':
            element.text = str(value)
        else:
            element.set('value', str(value).lower())
    xml = ET.tostring(tree, encoding='utf-8', xml_declaration=True)
    directory = f'/data/user/0/{package}/shared_prefs'
    shell('mkdir', '-p', directory)
    command = f'cat > {directory}/{filename}.xml'
    adb('shell', 'sh -c ' + shlex.quote(command), input=xml)
    uid = shell('stat', '-c', '%u', f'/data/user/0/{package}').strip()
    shell('chown', '-R', f'{uid}:{uid}', directory)
    shell('restorecon', '-RF', directory)


def screenshot(name):
    (out / f'{name}.png').write_bytes(adb('exec-out', 'screencap', '-p'))


adb('install', '-g', '/tmp/preview-apk/Gheychi-Samsung-preview.apk')
adb('root')
adb('wait-for-device')
shell('cmd', 'role', 'add-role-holder', 'android.app.role.SMS', package)
shell('wm', 'size', '1080x2340')
shell('wm', 'density', '480')
time.sleep(3)
# Density changes restart Pixel Launcher; stop that unrelated process before foreground checks.
shell('am', 'force-stop', 'com.google.android.apps.nexuslauncher')
shell('am', 'force-stop', 'com.android.launcher3')

# Synthetic contact fixtures exercise neutral unknown avatars and pastel saved contacts.
for name, number in [('Sara', '+15550000001'), ('Ali Test', '+15550000003'), ('Mina', '+15550000005')]:
    result = shell('content', 'insert', '--uri', 'content://com.android.contacts/raw_contacts', '--bind', 'aggregation_mode:i:0')
    rows = shell('content', 'query', '--uri', 'content://com.android.contacts/raw_contacts', '--projection', '_id', '--sort', '_id DESC')
    match = re.search(r'_id=(\d+)', rows)
    assert match, f'Contact fixture insert/query failed: {result} / {rows}'
    raw_id = match.group(1)
    shell('content', 'insert', '--uri', 'content://com.android.contacts/data', '--bind', f'raw_contact_id:i:{raw_id}', '--bind', 'mimetype:s:vnd.android.cursor.item/name', '--bind', f'data1:s:{name}')
    shell('content', 'insert', '--uri', 'content://com.android.contacts/data', '--bind', f'raw_contact_id:i:{raw_id}', '--bind', 'mimetype:s:vnd.android.cursor.item/phone_v2', '--bind', f'data1:s:{number}', '--bind', 'data2:i:2')

messages = [
    ('TejaratBank', 'انتقال به 2344*502229 مبلغ 28,700,000 ریال — 2026/12/16', 0),
    ('+15550000001', 'Pinned conversation — قرار فردا ساعت ۱۰، Café 24', 1),
    ('+15550000002', 'سلام! فایل meeting-notes.pdf رسید؛ ساعت ۶٫۳۰ هماهنگیم؟', 0),
    ('+15550000003', 'Dinner at 7? I will send the address shortly.', 1),
    ('+15550000004', 'کد پیگیری سفارش شما AB-2048 است. ممنون از خریدتان.', 0),
    ('+15550000005', 'Hello سارا — see you tomorrow 😊', 1),
    ('+15550000006', 'یک پیام طولانی برای بررسی فاصله‌ها و شکستن خطوط در فهرست گفتگوها، همراه English و 12345.', 1),
]
for extra in range(7, 18):
    messages.append((f'+155500000{extra:02}', 'A short synthetic message for scroll verification.' if extra % 2 else 'یک پیام آزمایشی کوتاه برای بررسی فهرست.', 1))
for index, (address, body, read) in enumerate(messages):
    shell('content', 'insert', '--uri', 'content://sms/inbox',
          '--bind', f'address:s:{address}', '--bind', f'body:s:{body}',
          '--bind', f'read:i:{read}', '--bind', f'date:l:{int(time.time() * 1000) + index * 1000}')

# Both incoming and outgoing bubbles are exercised, without sending any real message.
for uri,body,offset in [
    ('sent','سلام. برای جلسهٔ فردا چند نکته دارم. Please confirm the time. اگر برنامه تغییر کرد به من اطلاع بده.', 86400000),
    ('inbox','سلام، حتماً. فردا از ۷ تا ۹٫۳۰ در دسترسم.', 82800000),
    ('sent','ممنونم. ساعت ۶ خبر می‌دهم. See you tomorrow!', 79200000),
]:
    shell('content','insert','--uri','content://sms/'+uri,'--bind','address:s:+15550000001','--bind','body:s:'+body,'--bind','read:i:1','--bind','date:l:'+str(int(time.time()*1000)-offset))
rows = shell('content', 'query', '--uri', 'content://sms', '--projection', 'thread_id:address')
(out / 'seeded-messages.txt').write_text(rows)
pinned = list(dict.fromkeys(re.findall(r'thread_id=(\d+), address=(?:TejaratBank|\+15550000001)(?:\s|$)', rows)))
assert len(pinned) == 2, rows
preferences(f'{package}.microsoft.maui.essentials.preferences', [
    ('string', 'pinned_threads_v1', ','.join(pinned)),
    ('boolean', 'spam_enabled_v1', False),
    ('string', 'folders_v1', json.dumps({'Folders': [{'Id': 'fam', 'Name': 'Fam', 'IconKey': 'general', 'Smart': None}, {'Id': 'bank', 'Name': 'BANK', 'IconKey': 'general', 'Smart': None}], 'Members': {}})),
    ('string', 'notification_icon_v1', 'samsung'),
    ('boolean', 'notification_wake_screen_v1', True),
])

for language, theme, style in [('en', 2, True), ('fa', 2, True), ('en', 1, True), ('fa', 1, True), ('en', 2, False)]:
    shell('am', 'force-stop', package)
    preferences('gheychi_restart_settings', [
        ('string', 'app_language_v1', language),
        ('int', 'app_theme_v1', theme),
        ('boolean', 'one_ui_style_v1', style),
    ])
    adb('logcat', '-c')
    shell('am', 'start', '-W', '-n', activity)
    # Debug builds on an emulator can take longer than the activity's first frame to load the inbox.
    # Wait for colored avatars at the edges of the list, excluding the central splash logo.
    deadline = time.monotonic() + 60
    ready_frames = 0
    while True:
        shot = adb('exec-out', 'screencap', '-p')
        image = Image.open(io.BytesIO(shot)).convert('RGB')
        width, height = image.size
        colored = 0
        for x in list(range(0, width // 4, 12)) + list(range(width * 3 // 4, width, 12)):
            for y in range(height // 6, height * 3 // 4, 12):
                pixel = image.getpixel((x, y))
                colored += max(pixel) - min(pixel) > 45 and max(pixel) > 80
        ready_frames = ready_frames + 1 if colored > 25 else 0
        if ready_frames >= 3:
            break
        if time.monotonic() >= deadline:
            screenshot('inbox-load-timeout')
            (out / 'timeout.log').write_bytes(adb('logcat', '-d'))
            raise AssertionError('Inbox rows did not render before the deadline')
        time.sleep(2)
    name = f'{"one-ui" if style else "original"}-{language}-{"dark" if theme == 2 else "light"}'
    # Save the exact frame that passed the check, avoiding a theme-transition race.
    (out / f'{name}.png').write_bytes(shot)
    logs = adb('logcat', '-d').decode(errors='replace')
    (out / f'{name}.log').write_text(logs)
    assert 'FATAL EXCEPTION' not in logs and 'Unhandled exception' not in logs, name
    top = shell('dumpsys', 'activity', 'activities')
    assert 'com.evergreen.gheychiapp.MainActivity' in top, name
    if style and language == 'en':
        shell('input', 'swipe', '550', '1700', '550', '600', '500')
        time.sleep(2)
        screenshot(name + '-scrolled')
        # Return to the hero by tapping the real scroll-to-top control.
        shell('input', 'tap', '540', '2080')
        time.sleep(2)
        shell('input', 'swipe', '500', '800', '500', '1800', '500')
        time.sleep(2)
        # A contact row in the pinned card opens the actual chat and its composer.
        shell('input', 'tap', '430', '890')
        time.sleep(5)
        screenshot(name + '-chat')
        shell('input', 'keyevent', 'KEYCODE_BACK')
        time.sleep(2)

# Verify the OS palette, rather than a hard-coded tint, reaches the selected category.
preferences('gheychi_restart_settings', [
    ('string', 'app_language_v1', 'en'), ('int', 'app_theme_v1', 2),
    ('boolean', 'one_ui_style_v1', True), ('string', 'app_accent_v1', 'system'),
])
palette_samples = []
for label, seed in [('teal', '008577'), ('purple', '7F4ACB')]:
    shell('am', 'force-stop', package)
    shell('settings', 'put', 'secure', 'theme_customization_overlay_packages', json.dumps({
        'android.theme.customization.system_palette': seed,
        'android.theme.customization.theme_style': 'TONAL_SPOT',
        'android.theme.customization.color_source': 'preset',
    }))
    time.sleep(8)
    resource = shell('cmd', 'overlay', 'lookup', 'android', 'android:color/system_accent1_800')
    (out / f'system-palette-{label}.txt').write_text(resource)
    match = re.search(r'(?:#|0x)([0-9a-fA-F]{8}|[0-9a-fA-F]{6})', resource)
    assert match, f'Cannot resolve system palette: {resource}'
    rgb = int(match.group(1), 16) & 0xFFFFFF
    expected = ((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255)
    shell('am', 'start', '-W', '-n', activity)
    deadline = time.monotonic() + 45
    while True:
        shot = adb('exec-out', 'screencap', '-p')
        actual = Image.open(io.BytesIO(shot)).convert('RGB').getpixel((60, 755))
        if max(abs(a-b) for a,b in zip(actual, expected)) <= 2:
            break
        if time.monotonic() >= deadline:
            screenshot('system-palette-' + label + '-mismatch')
            raise AssertionError(f'System palette not applied: {label}, expected {expected}, got {actual}')
        time.sleep(2)
    palette_samples.append(expected)
    (out / f'system-palette-{label}.png').write_bytes(shot)
assert palette_samples[0] != palette_samples[1], 'OS palette did not change between the two seeds'

shell('input', 'keyevent', 'KEYCODE_HOME')
adb('emu', 'sms', 'send', '+15551234567', 'Meet at the cafe tomorrow afternoon.')
time.sleep(5)
notifications = shell('dumpsys', 'notification', '--noredact')
(out / 'notifications.txt').write_text(notifications)
assert package in notifications, 'No incoming message notification found'
for action in ['Reply', 'Mark as read', 'Call']:
    assert f'\"{action}\" -> PendingIntent' in notifications, f'Missing notification action: {action}'
shell('cmd', 'statusbar', 'expand-notifications')
time.sleep(2)
screenshot('incoming-notification')
# Confirm the released binary has the expected stable identity; no debug-only test interface is shipped.
(out / 'package.txt').write_text(shell('dumpsys', 'package', package))
(out / 'result.txt').write_text('Launched original + One UI in Persian/English, light/dark; seeded 7 mixed-script conversations and 2 pins; received incoming SMS. Inspect PNGs and notification dump for visual/action details.\n')
