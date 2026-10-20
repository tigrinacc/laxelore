"""Nomes do cliente 2008 (korea Param.pda) em português.

Os nomes próprios seguem a grafia que o cliente inglês de ago/2008 usa nas quests
(GABIN, SCHATTEN YAGER, KIRION, IMOSIF, SCHIEREN, ASHANTI, NAOMI, ZICRION, FLORA, SPANKLE,
BART, LORENCE, ALBERT, SWELL, ALEX...). Nomes comuns de monstros foram traduzidos.
"""

MAPS = {
    40000: ("Intro", "Abertura"),
    40001: ("SpiritIsland", "Ilha dos Espíritos"),
    40002: ("WindSongForest", "Floresta Canção do Vento"),
    40003: ("DuskSongForest", "Floresta Canção do Crepúsculo"),
    40004: ("Catacomb1", "Catacumbas — 1º subsolo"),
    40005: ("Catacomb2", "Catacumbas — 2º subsolo"),
    40006: ("Mioden", "Mioden"),
    40007: ("RichSavanna", "Savana Fértil"),
    40008: ("WildSavanna", "Savana Selvagem"),
    40009: ("SpiritPassage", "Passagem dos Espíritos"),
    40010: ("SpiritCave", "Caverna Secreta dos Espíritos"),
    40011: ("WindSongPassage", "Passagem Canção do Vento"),
    50001: ("EvilSpiritIsland", "Ilha dos Espíritos Malignos"),
    50002: ("StormSongForest", "Floresta Canção da Tempestade"),
    50003: ("EvilPassage", "Passagem dos Espíritos Malignos"),
    50004: ("EvilCave", "Caverna Secreta dos Espíritos Malignos"),
}

NPC = {
    "가빈": "Gabin", "길로퍼": "Gilopher", "퍼슨스": "Persons", "골덴": "Golden", "빌로퍼": "Bilopher",
    "시에라": "Sierra", "페트리샤": "Patricia", "들뤼즈": "Deleuze", "셀린": "Celine", "제시카": "Jessica",
    "루이즈": "Louise", "카푸르": "Kapur", "레나": "Lena", "크리스토퍼": "Christopher", "다시마": "Dashima",
    "플레버": "Flavor", "휘나": "Huina", "스미스": "Smith", "스팽클": "Spankle", "리오넬": "Lionel",
    "키리온": "Kirion", "이모시프": "Imosif", "쉬레인": "Schieren", "아샨티": "Ashanti", "제롬": "Gerome",
    "나오미": "Naomi", "지크리온": "Zicrion", "플로라": "Flora", "샤텐야거": "Schatten Yager",
    "킨스키": "Kinski", "레이널드": "Reynold", "제럴드": "Gerald", "코코": "Coco", "랜지": "Rangi",
    "키안": "Kian", "앨런": "Allen", "맥스필드": "Maxfield", "야콥": "Jakob", "베르그덴": "Bergden",
    "앤더슨": "Anderson", "프레드릭": "Frederick", "리아": "Lia", "벤틀리": "Bentley", "한스": "Hans",
    "마리오": "Mario", "아코토": "Akoto", "아난": "Anan", "펠레": "Pelé", "타키에": "Takie",
    "에쿠반": "Ekuban", "존": "John", "리치먼드": "Richmond", "조지": "George", "에릭": "Eric",
    "라자크": "Razak", "새뮤얼": "Samuel", "주디스": "Judith", "레이첼": "Rachel", "토마스": "Thomas",
    "도로시": "Dorothy", "엘더스": "Elders", "라토": "Rato", "리넷": "Lynette", "니아": "Nia",
    "아이린": "Irene", "타르코": "Tarko", "게슬": "Gessel", "헤딘": "Hedin", "산토스": "Santos",
    "더트": "Dirt", "카를로스": "Carlos", "라이언의 시체": "Corpo de Ryan", "마를렌": "Marlene",
    "반제라스": "Vanzeras", "벤": "Ben", "로파노프": "Lopanov", "크리스": "Chris", "조안": "Joan",
    "다이안": "Diane", "슈": "Sue", "루미안": "Lumian", "옥토버": "October", "지퍼": "Zipper",
    "사자": "Leão", "제니퍼": "Jennifer", "엘다": "Elda", "바네사": "Vanessa", "에스델": "Esther",
    "올가": "Olga", "로잔나": "Rosanna", "에리카": "Erica", "베나지르": "Benazir", "파씨어": "Passier",
    "알렉스": "Alex", "버트": "Bart", "올리버": "Oliver", "블리에": "Blier", "넬": "Nell", "이드": "Ide",
    "하위즈": "Howies", "톰": "Tom", "모리츠": "Moritz", "가두엘": "Gaduel", "검정 고양이": "Gato preto",
    "노란 고양이": "Gato amarelo", "로렌스": "Lorence", "사뮤엘": "Samuel", "그리고렐": "Grigorel",
    "도널드": "Donald", "스웰": "Swell", "라파포트": "Rapaport", "에밀리": "Emily", "알버트": "Albert",
    "레아": "Lea", "타이론": "Tyrone", "리차드": "Richard", "첫번째 두루마리": "Primeiro pergaminho",
    "두번째 두루마리": "Segundo pergaminho", "세번째 두루마리": "Terceiro pergaminho", "짐 수레": "Carroça",
    "검은 달꽃": "Flor-da-lua negra", "여신상": "Estátua da deusa", "묘지 유적": "Ruínas do cemitério",
    "경비병": "Guarda", "포탈": "Portal",
}

TITLES = {
    "일반 무기 상인": "Armas comuns", "고급 무기 상인": "Armas de qualidade", "무기구 상인": "Equipamento de armas",
    "중갑 상인": "Armaduras pesadas", "경갑 상인": "Armaduras leves", "로브 상인": "Robes",
    "액세서리 상인": "Acessórios", "잡화 상인": "Mercador", "아이템 강화 상인": "Refinamento de itens",
    "제작 기술자": "Artesão", "레시피상인": "Receitas", "창고지기": "Armazém", "선장": "Capitão",
    "파이터 스킬마스터": "Mestre Fighter", "메카니션 스킬마스터": "Mestre Mechanician",
    "블레이드러너 스킬마스터": "Mestre Blade Runner", "레인져 스킬마스터": "Mestre Ranger",
    "나이트 스킬마스터": "Mestre Knight", "아탈란타 스킬마스터": "Mestre Atalanta",
    "메지션 스킬마스터": "Mestre Magician", "프리스트 스킬마스터": "Mestre Priest",
    "경비대장": "Capitão da guarda", "경비병": "Guarda", "건달": "Vadio", "시민": "Cidadão",
    "수집가": "Colecionadora", "학자": "Erudito", "선원": "Marinheiro", "훈련교관": "Instrutora",
    "방어구 제작자": "Armeiro", "조수": "Assistente", "부인": "Senhora", "주정뱅이": "Bêbado",
    "도서관 사서": "Bibliotecário", "동물": "Animal", "마법사": "Mago", "발굴단": "Escavação",
    "건축가": "Arquiteto", "미오덴": "Mioden", "포탈": "Portal", "0": "",
}

MONSTERS = {
    "허수아비": "Espantalho", "브링": "Bring", "다크브링": "Bring Sombrio", "브링프린스": "Príncipe Bring",
    "퓨링": "Puring", "다크퓨링": "Puring Sombrio", "딕스": "Dix", "다크딕스": "Dix Sombrio",
    "딕시": "Dixie", "다크딕시": "Dixie Sombria", "우드이터": "Devorador de Madeira",
    "다크콥스이터": "Devorador de Cadáveres", "라플레시아": "Rafflesia", "다크라플레시아": "Rafflesia Sombria",
    "포이즌 머쉬": "Cogumelo Venenoso", "네스티 머쉬": "Cogumelo Nojento",
    "다크포이즌 머쉬": "Cogumelo Venenoso Sombrio", "다크네스티 머쉬": "Cogumelo Nojento Sombrio",
    "자이언트 프로그": "Sapo Gigante", "다크자이언트 프로그": "Sapo Gigante Sombrio", "늑대": "Lobo",
    "지옥늑대": "Lobo Infernal", "긴팔원숭이": "Gibão", "다크긴팔원숭이": "Gibão Sombrio",
    "밀림호랑이": "Tigre da Selva", "어둠호랑이": "Tigre das Trevas", "악폭고릴라": "Gorila Feroz",
    "다크고릴라": "Gorila Sombrio", "슬라임": "Slime", "다크슬라임": "Slime Sombrio",
    "마리드 아쳐": "Marid Arqueiro", "마리드 어쌔신": "Marid Assassino", "마리드 워리어": "Marid Guerreiro",
    "마리드 워락": "Marid Bruxo", "다크 마리드 아쳐": "Marid Arqueiro Sombrio",
    "다크 마리드 어쌔신": "Marid Assassino Sombrio", "다크 마리드 워리어": "Marid Guerreiro Sombrio",
    "다크 마리드 워락": "Marid Bruxo Sombrio", "실버 미니그": "Minig Prateado", "미니그": "Minig",
    "베어고블린 워리어": "Goblin-urso Guerreiro", "베어고블린 바바리안": "Goblin-urso Bárbaro",
    "베어고블린 시어": "Goblin-urso Vidente", "고스트": "Fantasma", "스켈레탈 프라이어": "Esqueleto Frade",
    "스켈레탈 암즈맨": "Esqueleto Soldado", "스켈레탈 카발리스트": "Esqueleto Cabalista",
    "돌바람 정령": "Espírito do Vento de Pedra", "그렘린 시프": "Gremlin Ladrão",
    "그렘린 파이터": "Gremlin Lutador", "그렘린 메이지": "Gremlin Mago", "미메시스 파이터": "Mimesis Lutador",
    "미메시스 헌터": "Mimesis Caçador", "미메시스 메이지": "Mimesis Mago", "듄 스트라이커": "Dune Striker",
    "듄 스토거": "Dune Stalker", "듄 스팩터": "Dune Specter", "듄 홀더": "Dune Holder",
    "늪지악어": "Crocodilo do Pântano", "무쇠껍질 악어": "Crocodilo Couraçado",
    "스피릿 플렌트": "Planta Espiritual", "스피릿 메이플": "Bordo Espiritual",
    "와일드 버서커": "Selvagem Berserker", "와일드 워리어": "Selvagem Guerreiro",
    "와일드 스카우트": "Selvagem Batedor", "와일드 로그": "Selvagem Ladino", "바니로보": "Bunnyrobo",
    "이글솔져": "Soldado Águia", "데이워커": "Daywalker", "데이워커 메이지": "Daywalker Mago",
    "데이워커 파이터": "Daywalker Lutador", "데이워커 어쌔신": "Daywalker Assassino",
    "이블 플랜트": "Planta Maligna", "루인 라미아": "Lâmia das Ruínas", "용사의 망령": "Espectro do Herói",
    "가젤 암컷": "Gazela", "가젤 수컷": "Gazela Macho", "사향 가젤": "Gazela-almiscarada",
    "블레이드 혼": "Chifre-lâmina", "사바나 암사자": "Leoa da Savana", "사바나 수사자": "Leão da Savana",
    "블러디 레오": "Leo Sangrento", "로어링 레오": "Leo Rugidor", "크로우": "Corvo",
    "자이언트 크로우": "Corvo Gigante", "바분 원숭이": "Babuíno", "바분 바바리안": "Babuíno Bárbaro",
    "바분 샤먼": "Babuíno Xamã", "푸른 얼굴": "Cara Azul", "청색 늪지악어": "Crocodilo Azul do Pântano",
    "어린 청색악어": "Filhote de Crocodilo Azul", "소화불량에 걸린 악어": "Crocodilo com Indigestão",
    "레오파드": "Leopardo", "블랙 사벨": "Sabre Negro", "바람의 정령": "Espírito do Vento",
    "대지의 정령": "Espírito da Terra", "바이스 마리드 아처": "Marid Arqueiro Vil",
    "바이스 마리드 어쌔신": "Marid Assassino Vil", "바이스 마리드 워리어": "Marid Guerreiro Vil",
    "화이트 팽": "Presa Branca", "블랙 팽": "Presa Negra", "마리드 워 치프": "Chefe de Guerra Marid",
    "다크 마리드 워 치프": "Chefe de Guerra Marid Sombrio", "타니사": "Tanisa",
    "리더 커럽트": "Líder Corrupto", "길티고든": "Guilty Gordon",
}

COLLECT = {
    "블루도브": "Pomba-azul", "홍초롱": "Lanterna-vermelha", "붉은단지": "Pote Vermelho",
    "붉은손": "Mão Vermelha", "황금아지랭이": "Névoa Dourada", "땔감": "Lenha",
}

RACES = {"중립": "neutro", "마족": "demônio"}


def pt(table, ko, fallback=None):
    v = table.get(ko)
    return v if v else (fallback if fallback is not None else ko)
