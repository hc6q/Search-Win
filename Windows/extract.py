"""Regenerate the portable parts from the adjacent Swift sources."""
import json, re
from pathlib import Path

root = Path(__file__).resolve().parent
source = root.parent / 'Sources/Search'
shield = (source / 'Shield.swift').read_text()
def strings(s):
    return [json.loads(x) for x in re.findall(r'"(?:[^"\\]|\\.)*"', s)]
def entries(name):
    return strings(shield.split('let '+name+' = [')[1].split('\n    ]')[0])
(root/'shield.json').write_text(json.dumps(dict(domains=entries('unwanted'), slots=entries('slots')), indent=2)+'\n')
reader = (source/'Reader.swift').read_text()
dark = ''.join(strings(reader.split('let dark =')[1].split('static let sheet')[0]))
css = reader.split('static let sheet = [')[1].split('].joined()')[0]
css = ''.join(strings(css.replace('+ dark +', '+ '+json.dumps(dark)+' +')))
parts = reader.split('"""')
js = '\n'.join(x.replace('\\\\','\\').replace('\\"','"') for x in [parts[1],parts[3]])
(root/'reader.js').write_text('// Generated from Reader.swift (Office Commun, MIT)\n((sheet, readerLook) => {\n'+js+'\n})('+json.dumps(css)+', "system")\n')
