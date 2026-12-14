"""Export the editable Chinese lesson text without rebuilding the Windows program."""
import argparse
import json
import os
from pathlib import Path
import tempfile

root = Path(__file__).resolve().parents[1]


def export_text(course_path, destination):
    course = json.loads(course_path.read_text(encoding='utf-8-sig'))
    keys = ('name', 'minutes', 'brief', 'idea', 'hints')
    lessons = {lesson['id']: {key: lesson[key] for key in keys} for lesson in course['lessons']}
    if len(lessons) != len(course['lessons']):
        raise ValueError('Duplicate lesson identifier')
    pack = {'format': 'zhihuo.javascript.text-v1', 'revision': course['textRevision'], 'lessons': lessons}
    data = (json.dumps(pack, ensure_ascii=False, indent=2) + '\n').encode('utf-8')
    destination = destination.resolve()
    destination.parent.mkdir(parents=True, exist_ok=True)
    if destination.exists():
        prior = json.loads(destination.read_text(encoding='utf-8-sig'))
        if prior == pack:
            return
        if prior['revision'] >= pack['revision']:
            raise ValueError('Increase textRevision before publishing changed text')
    with tempfile.NamedTemporaryFile(dir=destination.parent, suffix='.tmp', delete=False) as staged:
        temporary = Path(staged.name)
        try:
            staged.write(data)
        except BaseException:
            staged.close()
            temporary.unlink(missing_ok=True)
            raise
    try:
        os.replace(temporary, destination)
    finally:
        temporary.unlink(missing_ok=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--out', type=Path, default=root/'dist/courses/javascript-text.json')
    args = parser.parse_args()
    export_text(root/'course/course.json', args.out)
    print(args.out.resolve())
