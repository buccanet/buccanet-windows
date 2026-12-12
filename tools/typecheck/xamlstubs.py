"""Writes the partial classes the XAML compiler would emit (named fields, InitializeComponent) so the code-behind
type checks away from Windows, and names every event handler the XAML uses so a missing one fails the check."""
import pathlib
import re
import sys
import xml.etree.ElementTree as ET

ROOT, OUT = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
X = '{http://schemas.microsoft.com/winfx/2006/xaml}'
DEFAULT = '{http://schemas.microsoft.com/winfx/2006/xaml/presentation}'
ELSEWHERE = {
    'MicaBackdrop': 'Microsoft.UI.Xaml.Media', 'SolidColorBrush': 'Microsoft.UI.Xaml.Media', 'TranslateTransform': 'Microsoft.UI.Xaml.Media',
    'Run': 'Microsoft.UI.Xaml.Documents', 'Hyperlink': 'Microsoft.UI.Xaml.Documents', 'KeyboardAccelerator': 'Microsoft.UI.Xaml.Input',
    'Rectangle': 'Microsoft.UI.Xaml.Shapes', 'Polygon': 'Microsoft.UI.Xaml.Shapes', 'Ellipse': 'Microsoft.UI.Xaml.Shapes',
}
EVENT = re.compile(r'^(Click|Tapped|DoubleTapped|RightTapped|KeyDown|PreviewKeyDown|TextChanged|SelectionChanged|ItemClick|Loaded|Unloaded|ViewChanged|Toggled|QuerySubmitted|ContainerContentChanging|Pointer\w+|Manipulation\w+|DateChanged|SizeChanged|Drag\w+|Drop|Paste|ContextRequested|TextComposition\w+|Invoked|ItemInvoked|SelectionChanged|BackRequested|DisplayModeChanged)$')

parts = []
for path in sorted(ROOT.rglob('*.xaml')):
    if '/obj/' in str(path) or '/bin/' in str(path):
        continue
    tree = ET.fromstring(path.read_text(encoding='utf-8'))
    cls = tree.get(X + 'Class')
    if not cls:
        continue
    namespace, name = cls.rsplit('.', 1)
    fields, handlers = [], set()
    for element in tree.iter():
        for key, value in element.attrib.items():
            if EVENT.match(key) and not value.startswith('{'):
                handlers.add(value)
        field = element.get(X + 'Name')
        if not field or element is tree:
            continue
        tag = element.tag
        if tag.startswith(DEFAULT):
            local = tag[len(DEFAULT):]
            if '.' in local:
                continue
            kind = f"{ELSEWHERE.get(local, 'Microsoft.UI.Xaml.Controls')}.{local}"
        elif tag.startswith('{using:'):
            using, local = tag[7:].split('}')
            kind = f'{using}.{local}'
        else:
            sys.exit(f'unknown tag {tag} in {path}')
        fields.append(f'        internal global::{kind} {field} = null!;')
    access = 'public' if tree.tag.endswith('Application') else 'private'
    checks = ''.join(f'        internal const string Handler{i} = nameof({h});\n' for i, h in enumerate(sorted(handlers)))
    parts.append(f'namespace {namespace}\n{{\n    partial class {name}\n    {{\n' + '\n'.join(fields)
                 + f'\n        {access} void InitializeComponent() {{ }}\n{checks}    }}\n}}\n')
OUT.parent.mkdir(parents=True, exist_ok=True)
OUT.write_text('#nullable enable\n' + '\n'.join(parts))
print(f'stubs for {len(parts)} XAML files')
