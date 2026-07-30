import sys

with open(r'C:\Unity\Block\Assets\Scripts\Simulation\SimulationRunner.cs', 'r', encoding='utf-8') as f:
    lines = f.readlines()

def replace_line(num, new_text):
    indent = lines[num-1][:lines[num-1].find(lines[num-1].lstrip())]
    lines[num-1] = indent + new_text + '\n'

replace_line(590, 'ShowSubtitle("주방장: 몇 분이신가요?\\n<size=30>(좌클릭 또는 스페이스 바를 누르세요!)</size>");')
replace_line(594, 'ShowGuestSubtitle($"손님: {cmd.count} 명이요.\\n<size=30>(좌클릭 또는 스페이스 바를 누르세요!)</size>");')
replace_line(598, 'ShowSubtitle("주방장: 이쪽에 앉으세요.\\n<size=30>(좌클릭 또는 스페이스 바를 누르세요!)</size>");')
replace_line(671, 'ShowSubtitle("주방장: 주문하시겠어요?\\n<size=30>(좌클릭 또는 스페이스 바를 누르세요!)</size>");')
replace_line(675, 'ShowGuestSubtitle($"손님: {selectedFoodCount} 가지 음식을 주문할게요.\\n<size=30>(좌클릭 또는 스페이스 바를 누르세요!)</size>");')
replace_line(679, 'ShowSubtitle("주방장: 어떤 음식이신가요?\\n<size=30>(좌클릭 또는 스페이스 바를 누르세요!)</size>");')
replace_line(694, 'ShowSubtitle("<size=30>[이동: WASD / 회전: 우클릭 드래그]\\n손님에게 다가가 터치하세요!</size>");')
replace_line(716, 'if (string.IsNullOrEmpty(foodName)) foodName = "피자";')
replace_line(718, 'Debug.Log($"[OrderFood] 음식 주문: {foodName}");')
replace_line(724, 'guestLine = $"손님: 저기요! {foodName} 주세요.";')
replace_line(726, 'guestLine = $"손님: 그리고 {foodName}도 주세요.";')
replace_line(728, 'ShowGuestSubtitle($"{guestLine}\\n<size=30>(좌클릭 또는 스페이스 바를 누르세요!)</size>");')
replace_line(734, 'chefResponse = "주방장: 네, 알겠습니다!\\n<size=30>(좌클릭 또는 스페이스 바를 누르세요!)</size>";')
replace_line(736, 'chefResponse = "주방장: 알겠습니다!\\n<size=30>(좌클릭 또는 스페이스 바를 누르세요!)</size>";')
replace_line(749, 'ShowSubtitle("주방장: 요리를 시작합니다!\\n<size=30>(좌클릭 또는 스페이스 바를 누르세요!)</size>");')
replace_line(762, 'ShowSubtitle("주방장: 요리 중입니다... (조리대로 이동하세요)\\n<size=30>[이동: WASD / 회전: 우클릭 드래그]</size>");')
replace_line(835, 'ShowSubtitle("주방장: 음식을 들었습니다!\\n<size=30>손님이 있는 테이블로 다가가 터치하세요.</size>");')
replace_line(843, 'ShowGuestSubtitle("손님: 감사합니다!\\n<size=30>(좌클릭 또는 스페이스 바를 누르세요!)</size>");')

with open(r'C:\Unity\Block\Assets\Scripts\Simulation\SimulationRunner.cs', 'w', encoding='utf-8') as f:
    f.writelines(lines)
