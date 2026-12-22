"""Create the asset-by-asset index from the archives and the Unity authoring log."""
from collections import Counter
from hashlib import sha256
from pathlib import Path
import argparse
import json
import re

from import_supplied_art import ROOT, entries


ROOMS = {
    "01-guard-room": "감시실", "02-lobby": "로비", "03-storage": "창고",
    "04-staff-room": "숙직실", "05-counter": "카운터", "06-hall": "홀",
    "07-exterior": "외부 주차장", "08-chase-corridor": "카운터 연결 복도",
    "09-tentacle-corridor": "홀 연결 복도", "10-upper-detour": "상부 우회로",
    "11-lower-detour": "하부 우회로",
}

AUDIO = {
    "Bell.mp3": ("벨", "1일차 감시실에서 근무를 시작할 때", "가이드 사용처 공란"),
    "Door.mp3": ("문 열림·닫힘", "방 사이 이동에 성공했을 때", "공통 가이드"),
    "Drowning.mp3": ("익사", "1일차 시간 초과 후 익사 연출이 진행되는 동안", "1일차 가이드"),
    "Fast clock.mp3": ("빠른 초침", "유효한 사건 타이머의 마지막 10초", "인벤토리·일시정지 중 일시정지"),
    "Flashlight-off.mp3": ("손전등 끄기", "전원을 끄거나 켜진 손전등의 장비를 해제할 때", "가이드의 Flashligft-off.mp3는 오기"),
    "Flashlight-on.mp3": ("손전등 켜기", "손전등을 장착한 뒤 F를 눌러 전원을 켤 때", "장착·재장착 시 기본값은 꺼짐"),
    "Glitch.mp3": ("CCTV 잡음", "5일차 신호가 끊긴 CCTV 채널이 열린 동안 반복", "닫거나 정상 채널로 전환하면 정지"),
    "Item pick-up.mp3": ("아이템 획득", "보관함에서 물건을 꺼내거나 주요 증거를 획득할 때", "보관함에 넣기·가방 내 이동·재장착은 무음"),
    "Keyboard.mp3": ("키보드 입력", "5일차 컴퓨터와 숫자 퍼즐에서 입력할 때", "가이드에 사용처 없음"),
    "Microwave.mp3": ("전자레인지 완료음", "1일차 우유 가열이 완료돼 데운 우유가 준비될 때", "1일차 가이드"),
    "Paper.mp3": ("종이 넘김", "규칙서를 열거나 2–5일차 노트의 페이지를 좌우로 바꿀 때", "공통 가이드"),
    "Walking.mp3": ("발소리", "실제로 이동하는 동안 반복", "달릴 때 1.44배 속도"),
}

ANIMATIONS = {
    "human_walk.gif": ("플레이어 보행 GIF", "플레이어 걷기 7프레임"),
    "human_side_run.gif": ("플레이어 달리기 GIF", "플레이어 달리기 7프레임"),
    "hall_monster_side.gif": ("괴물 측면 GIF", "4일차 낙하자 12프레임"),
    "cup_flow.gif": ("컵 범람 시작 GIF", "1일차 홀 컵이 커피를 쏟기 시작하는 13프레임"),
    "cup_swing.gif": ("컵 흔들림 GIF", "1일차 홀 컵이 커피를 쏟는 동안 반복하는 8프레임"),
}

PLACEMENTS = {
    "cctv-number.png": "5일차 CCTV 복구 숫자 표식",
    "trap-marker.png": "4일차 함정 설치 후보",
    "employee-badge-target.png": "5일차 창고 보관함과 인벤토리의 명찰 아이콘",
    "employee-cup.png": "5일차 숙직실 사물함과 인벤토리의 컵 아이콘, 컵을 놓는 테이블",
    "wall-extinguisher.png": "4일차 소화기 보관함과 소화기 아이콘",
    "folded-net.png": "4일차 창고 보관함과 인벤토리의 포획용 그물 아이콘",
    "net-anchor-kit.png": "4일차 창고 보관함과 인벤토리의 그물 고정구 아이콘",
    "incident_archive_station.png": "5일차 감시실 시계 아래 서랍",
    "staff-roster-and-badges.png": "5일차 감시실 폐문서함",
    "staff-terminal.png": "5일차 숙직실의 CCTV 복구 컴퓨터",
    "day05_shadow.png": "5일차 숙직실에 나타나는 형체",
    "exit-confirmation-button.png": "5일차 외부 출구 안쪽의 퇴실 버튼",
    "chalk-board.png": "3일차 창고의 필기·지우기 칠판",
    "closing-checklist.png": "3일차 창고의 마감 점검표",
    "closing-notice.png": "3일차 홀의 의자 정리 안내문",
    "cup-rack-and-cloth.png": "2일차 카운터의 컵·행주 선반",
    "cup-warmer.png": "2일차 카운터의 물 데우기",
    "rulebook.png": "감시실 서랍과 인벤토리의 전임자 노트 아이콘",
    "chalk-eraser.png": "3일차 창고 도구함과 인벤토리의 칠판지우개 아이콘",
    "mocha-ingredients-and-recipe.png": "1일차 홀 서비스 선반",
    "storage-cabinet.png": "창고 수납장과 4일차 포획 장비 선반",
    "staff-lockers.png": "숙직실 사물함과 5일차 직원 컵 보관함",
}

STORAGE_FURNITURE = {
    "crate-front.png": "감시실 책상 서랍, 칠판 도구함, 직원 명찰 보관함",
    "locker-front.png": "1일차 카운터 냉장고",
    "shelf-front.png": "1일차 카운터 재료 선반",
}


def contents(paths):
    return {str(name): data for path in paths for name, data in entries(path)}


def row(values):
    return "| " + " | ".join(value.replace("|", r"\|") for value in values) + " |"


def build_report(audio, design, usage):
    lines = [
        "# 사운드·디자인 적용표", "",
        "사운드 13개와 디자인 249개를 원본 ZIP의 상대 경로로 정리했습니다.",
        "미리보기 폴더와 방 폴더에 같은 그림이 있는 경우 해당 방에 배치한 한 장을 가리킵니다.",
        "녹화용 시트, 장면 시안, 용도가 겹치는 그림은 맵의 벽면 자료에서 볼 수 있습니다.", "",
        "## 사운드", "", "| 원본 파일 | 에셋 | 적용 위치와 재생 조건 | 비고 |", "| --- | --- | --- | --- |",
    ]
    for path in sorted(audio):
        if path.endswith(".xlsx"):
            entry = ("사운드 사용처 가이드", "공통·1일차 재생 조건 확인", "제작 참고 자료")
        else:
            entry = AUDIO[path]
        lines.append(row((f"`{path}`", *entry)))

    sections = {
        "character": "캐릭터", "moving-object": "움직이는 컵", "furniture": "가구 원본",
        "maps": "방 콘셉트 원본", "cafe-map": "방별 레이어와 공통 자료", "cafe-map-previews": "별도 미리보기",
    }
    layers = {}
    for path, data in design.items():
        if path.endswith("/room.json"):
            plan = json.loads(data)
            for layer in plan["layers"]:
                key = path.rsplit("/", 1)[0] + "/" + layer["file"]
                labels = {p.get("code"): p.get("name", "") for p in plan.get("placements", []) if p.get("code")}
                layers[key] = labels.get(layer.get("source_code"), "")
    for section, title in sections.items():
        lines.extend(["", "## " + title, "", "| 원본 파일 | 에셋 | 적용 위치·방식 |", "| --- | --- | --- |"])
        for path in sorted(p for p in design if p.startswith(section + "/")):
            parts = path.split("/")
            file = parts[-1]
            room = ROOMS.get(parts[1], "")
            sprite = f"Assets/Art/{path}" if section in {"furniture", "maps"} else f"Assets/Art/Supplied/{path}"
            placement = usage.get(sprite)
            if section == "cafe-map-previews":
                original = path.replace("cafe-map-previews/", "cafe-map/", 1)
                assert sha256(design[path]).digest() == sha256(design[original]).digest(), path
                entry = ("이벤트 시안" if "event" in file else "방 미리보기", f"{room} 벽면 자료 · `{original}`와 동일")
            elif file in ANIMATIONS:
                entry = ANIMATIONS[file]
            elif file == "room.json":
                entry = ("방별 레이어·설계 좌표", f"{room}의 장식 레이어 배치와 배경 선택")
            elif file == "cafe.json":
                entry = ("11개 구역 연결도", "현재 게임의 방·복도 대응 대조에 사용")
            elif file == "README.md":
                entry = ("맵 에셋 제작 안내", "32px 기준, 레이어의 사용 조건·배치 해석에 참고")
            elif file == "animation.json":
                entry = ("컵 프레임 순서와 시간", "1일차 홀의 컵 23프레임 순서 및 100ms 간격")
            elif file == "flashlight-mask.json":
                entry = ("손전등 마스크 규격", "손전등 시야의 마스크 방향과 기준점")
            elif file == "monster-reference.json":
                entry = ("몬스터 방향·피벗 참고", "카운터 연결 복도 추격자 그림 배치 참고")
            elif section == "maps":
                number = int(file[:2])
                target = next(value for key, value in ROOMS.items() if key.startswith(f"{number:02}-"))
                entry = (f"{target} 방 콘셉트", placement + " / 기존 MapPieces 벽·소품 텍스처 추출 원본")
            elif section == "furniture":
                furniture = {"bed": "침대", "bench": "벤치", "cctv-desk": "CCTV 책상", "crate": "상자",
                             "locker": "사물함", "plant": "화분", "shelf": "선반", "staff-desk": "숙직 책상"}
                model, angle = file[:-4].rsplit("-", 1)
                if file in STORAGE_FURNITURE:
                    placement += " / " + STORAGE_FURNITURE[file]
                entry = (f"{furniture[model]} {'정면' if angle == 'front' else '등각'} 스프라이트", placement)
            else:
                label = describe(file, parts, layers.get(path))
                if file in PLACEMENTS:
                    if file in {"cctv-number.png", "trap-marker.png", "wall-extinguisher.png"}:
                        placement = f"{room} · {PLACEMENTS[file]}"
                    else:
                        placement = PLACEMENTS[file]
                entry = (label, placement)
            if not entry[1]:
                raise ValueError(f"No scene application is recorded for {path}")
            lines.append(row((f"`{path}`", *entry)))
    return "\n".join(lines) + "\n"


def describe(file, parts, source_label):
    if file == "preview.png": return "방 조립 미리보기"
    if file == "preview-event.png": return "이상현상 미리보기"
    if file in {"room.png", "guard_room.png"}: return "벽·바닥이 분리된 방 배경"
    if file.endswith("_sheet.png"): return "프레임 편집용 스프라이트 시트"
    if file.startswith("frame-"): return f"컵 애니메이션 {file[6:8]}번 프레임"
    if file.startswith("seat-"):
        number, part = re.match(r"seat-(\d+)-(.+)\.png", file).groups()
        label = {"table": "테이블", "chair": "의자", "chair-stacked": "뒤집은 의자"}[part]
        return f"{number}번 좌석 {label}"
    known = {
        "human_side": "플레이어 측면 대기", "monster-reference": "괴물 측면", "flashlight-mask": "손전등 알파 마스크",
        "contact-shadows": "가구 접지 그림자", "furniture_contact_shadows": "가구 접지 그림자",
        "trap-marker": "함정 후보 표시", "trap-installed": "설치된 그물 함정", "cctv-number": "CCTV 복구 숫자 배경",
        "cctv_feed_off": "CCTV 끊김 화면", "cctv_feed_normal": "CCTV 정상 화면", "doorway-spirit": "문턱을 넘는 영혼",
        "employee-shadow": "직원 그림자", "employee-cup": "직원의 컵", "employee-badge-target": "명찰 표식",
        "first-shadow-candidate": "홀 착석 그림자", "restless-chair-shadow": "움직이는 의자 그림자 시안",
        "spirit-e2": "홀에서 동행하는 영혼", "spirit-e3": "문 근처 영혼", "day05_shadow": "다섯 번째 밤의 그림자",
        "menu-board-anomaly": "게시판 이상현상", "chalk-hovering": "공중 분필", "floating-cup": "떠 있는 컵 시안",
        "inspection-hatch-closed": "닫힌 점검구", "inspection-hatch-open": "열린 점검구",
        "chalk-board": "칠판", "chalk-eraser": "칠판지우개", "chalk-stick": "놓인 분필",
        "closing-checklist": "마감 점검표", "menu-board": "정상 메뉴판", "menu-notice": "메뉴판 아래 안내문",
        "folded-net": "접힌 그물", "net-anchor-kit": "그물 고정구",
        "service-request-drawer": "수리 요청서가 든 서랍", "service-request-sheet": "수리 요청서",
        "cctv_housings": "CCTV 모니터 외장", "incident_archive_station": "사고 기록 보관 장치",
        "cctv_desk": "CCTV 책상", "cctv_chair": "감시실 의자", "rulebook": "전임자 규칙서",
        "sticky_note": "사장의 메모", "microphone": "CCTV 마이크", "wall_clock": "벽시계",
        "camera_view_controls": "CCTV 조작부"
    }
    stem = Path(file).stem
    if stem.startswith("player_reference_"): return "플레이어 대기 참고 자세 " + stem[-2:]
    if stem.startswith("tentacle-active-"): return "활성 촉수 " + stem[-1]
    if stem.startswith("hazard-trace-"): return "촉수 위험 표시 " + stem[-1]
    return known.get(stem) or source_label or ("가구" if "furniture" in parts else "맵 레이어") + f" · {stem}"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("sound_zip", type=Path)
    parser.add_argument("design_zip", type=Path)
    parser.add_argument("unity_usage", type=Path)
    args = parser.parse_args()
    audio = contents([args.sound_zip])
    design = contents([args.design_zip])
    usage = dict(line.split("\t", 1) for line in args.unity_usage.read_text(encoding="utf-8-sig").splitlines())
    report = build_report(audio, design, usage)
    counts = Counter(re.findall(r"^\| `([^`]+)` \|", report, flags=re.MULTILINE))
    assert counts == Counter(audio.keys()) + Counter(design.keys())
    path = ROOT / "Docs/AssetIntegration.md"
    path.write_text(report, encoding="utf-8")
    print(f"{len(audio) + len(design)} archived files documented in {path}")


if __name__ == "__main__":
    main()
