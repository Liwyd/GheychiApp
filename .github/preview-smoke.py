"""Fork-only device smoke check using synthetic messages; never touches a user's phone."""
from pathlib import Path
import re
import io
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
    command = f'cat > shared_prefs/{filename}.xml'
    adb('shell', f'run-as {package} sh -c {shlex.quote(command)}', input=xml)


def screenshot(name):
    (out / f'{name}.png').write_bytes(adb('exec-out', 'screencap', '-p'))


adb('install', '-g', '/tmp/preview-apk/Gheychi-OneUI-preview.apk')
adb('root')
adb('wait-for-device')
shell('cmd', 'role', 'add-role-holder', 'android.app.role.SMS', package)
shell('run-as', package, 'mkdir', '-p', 'shared_prefs')

messages = [
    ('TejaratBank', 'انتقال به 2344*502229 مبلغ 28,700,000 ریال — 2026/12/16', 0),
    ('+15550000001', 'Pinned conversation — قرار فردا ساعت ۱۰، Café 24', 1),
    ('+15550000002', 'سلام! فایل meeting-notes.pdf رسید؛ ساعت ۶٫۳۰ هماهنگیم؟', 0),
    ('+15550000003', 'Dinner at 7? I will send the address shortly.', 1),
    ('+15550000004', 'کد پیگیری سفارش شما AB-2048 است. ممنون از خریدتان.', 0),
    ('+15550000005', 'Hello سارا — see you tomorrow 😊', 1),
    ('+15550000006', 'یک پیام طولانی برای بررسی فاصله‌ها و شکستن خطوط در فهرست گفتگوها، همراه English و 12345.', 1),
]
for index, (address, body, read) in enumerate(messages):
    shell('content', 'insert', '--uri', 'content://sms/inbox',
          '--bind', f'address:s:{address}', '--bind', f'body:s:{body}',
          '--bind', f'read:i:{read}', '--bind', f'date:l:{int(time.time() * 1000) + index * 1000}')

rows = shell('content', 'query', '--uri', 'content://sms', '--projection', 'thread_id:address')
(out / 'seeded-messages.txt').write_text(rows)
pinned = re.findall(r'thread_id=(\d+), address=(?:TejaratBank|\+15550000001)(?:\s|$)', rows)
assert len(pinned) == 2, rows
preferences(f'{package}.microsoft.maui.essentials.preferences', [
    ('string', 'pinned_threads_v1', ','.join(pinned)),
    ('boolean', 'spam_enabled_v1', False),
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
        ready_frames = ready_frames + 1 if colored > 80 else 0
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
(out / 'result.txt').write_text('Launched original + One UI in Persian/English, light/dark; seeded 7 mixed-script conversations and 2 pins; received incoming SMS. Inspect PNGs and notification dump for visual/action details.\n')
