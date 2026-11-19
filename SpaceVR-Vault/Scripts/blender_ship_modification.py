# -*- coding: utf-8 -*-
"""
Blender скрипт для модификации модели корабля SpaceVR:
1. Добавление футуристичных элементов (светодиоды, решётки, панели)
2. Установка Thrustmaster руля в кабину
3. Настройка материалов и текстур

Запуск: Blender → Scripting → Run Script → blender_ship_modification.py
"""

import bpy
import mathutils
import os

# =============================================================================
# НАСТРОЙКИ
# =============================================================================

class Settings:
    """Параметры модификации"""
    
    # Общие настройки
    ADD_FUTURISTIC_ELEMENTS = True  # Добавлять футуристичные элементы
    FUTURE_COLOR_1 = (0, 0.8, 1)   # Голубой неон (светодиоды)
    FUTURE_COLOR_2 = (1, 0.5, 0.2) # Оранжевый неон (акцентные линии)
    
    # Материал Thrustmaster руля
    THRUSTMASTER_MATERIAL = True   # Применить футуристичный материал
    
    # Элементы для добавления
    LED_STRIP_COUNT = 4            # Количество светодиодных полос
    GRID_PANEL_SIZE = 1.5          # Размер сеточной панели (метры)
    
    # Позиция Thrustmaster руля (в координатах кабины)
    THRUSTMASTER_POSITION_OFFSET = (0, 0.8, -1.2)  # x, y, z относительно центра
    
# =============================================================================
# ФУНКЦИИ ДЛЯ ДОБАВЛЕНИЯ ЭЛЕМЕНТОВ
# =============================================================================

def add_led_strip(parent_obj, count=4, color=None):
    """
    Добавить светодиодную полосу к объекту
    
    Args:
        parent_obj: Родительский объект (кабина корабля)
        count: Количество полос
        color: Цвет неона (tuple RGB)
    """
    if not Settings.ADD_FUTURISTIC_ELEMENTS:
        return []
    
    strips = []
    # Получаем размер родителя
    parent_bounds = parent_obj.bound_box
    center = mathutils.Vector((
        (parent_bounds[0][0] + parent_bounds[2][0]) / 2,
        (parent_bounds[0][1] + parent_bounds[2][1]) / 2,
        (parent_bounds[0][2] + parent_bounds[2][2]) / 2
    ))
    
    for i in range(count):
        # Создаём полосу-призму
        bpy.ops.mesh.primitive_cylinder_add(
            radius=0.08, depth=1.5, location=center, rotation=(0, math.radians(i * 90), 0)
        )
        
        # Назначаем материал с неоновым свечением
        material_name = f"SpaceVR_LED_{i+1}"
        if material_name not in bpy.data.materials:
            mat = bpy.data.materials.new(name=material_name)
            mat.use_nodes = True
            bsdf = mat.node_tree.nodes["Principled BSDF"]
            
            # Настройка цвета неона
            bsdf.inputs['Base Color'].default_value = color if color else Settings.FUTURE_COLOR_1
            bsdf.inputs['Emission'].default_value = 2.0
            bsdf.inputs['Emission Color'].default_value = color if color else Settings.FUTURE_COLOR_1
            bsdf.inputs['Roughness'].default_value = 0.3
            
            mat.name = material_name
        
        bpy.context.object.data.materials.append(bpy.data.materials[material_name])
        
        # Добавляем пустой объект для позиционирования (удобно в Unity)
        empty_name = f"LED_Strip_{i+1}"
        bpy.ops.object.empty_add(location=center)
        bpy.context.object.name = empty_name
        bpy.context.object.empty_type = 'CUBE'
        bpy.context.object.rotation_mode = 'XYZ'
        
        strips.append(bpy.data.objects[empty_name])
    
    return strips


def add_grid_panel(parent_obj, size=1.5):
    """
    Добавить декоративную сеточную панель
    
    Args:
        parent_obj: Родительский объект
        size: Размер панели в метрах
    """
    if not Settings.ADD_FUTURISTIC_ELEMENTS:
        return None
    
    # Создаём плоскость для сетки
    bpy.ops.mesh.primitive_uv_grid_add(
        ring_count=1, circle_resolution=size * 4, radius=size / 2, align='WORLD'
    )
    
    # Назначаем материал с текстурой сетки
    material_name = "SpaceVR_Grid_Panel"
    if material_name not in bpy.data.materials:
        mat = bpy.data.materials.new(name=material_name)
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes["Principled BSDF"]
        
        bsdf.inputs['Base Color'].default_value = (0.1, 0.1, 0.15)
        bsdf.inputs['Emission'].default_value = 0.5
        bsdf.inputs['Roughness'].default_value = 0.8
        
        mat.name = material_name
    
    bpy.context.object.data.materials.append(bpy.data.materials[material_name])
    
    # Позиционируем панель
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.object.select_set(True)
    bpy.context.view_layer.objects.active = bpy.context.object
    bpy.context.object.location = (0, -size/2, size/2 + 0.1)
    
    return bpy.data.objects[bpy.context.object.name]


def add_thrustmaster_wheel(parent_obj):
    """
    Добавить модель Thrustmaster руля в кабину
    
    Args:
        parent_obj: Родительский объект (кабина корабля)
    """
    if not Settings.ADD_FUTURISTIC_ELEMENTS:
        return None
    
    # Создаём контейнер для руля
    wheel_container = bpy.data.objects.new("SpaceVR_Thrustmaster_Wheel", None)
    bpy.context.collection.objects.link(wheel_container)
    
    # Получаем позицию относительно центра кабины
    offset = mathutils.Vector(Settings.THRUSTMASTER_POSITION_OFFSET)
    
    # Создаём основные части руля
    
    # 1. Основание (стакан)
    bpy.ops.mesh.primitive_cone_add(
        radius1=0.3, radius2=0.15, depth=0.8, location=(offset.x, offset.y - 0.5, offset.z), rotation=(math.radians(90), 0, 0)
    )
    bpy.context.object.name = "Thrustmaster_Base"
    
    # Материал основания
    mat_name = "SpaceVR_Thrustmaster_Base"
    if mat_name not in bpy.data.materials:
        mat = bpy.data.materials.new(name=mat_name)
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes["Principled BSDF"]
        bsdf.inputs['Base Color'].default_value = (0.15, 0.12, 0.1)
        bsdf.inputs['Roughness'].default_value = 0.7
        mat.name = mat_name
    
    bpy.context.object.data.materials.append(bpy.data.materials[mat_name])
    
    # 2. Рулевое колесо (обод)
    bpy.ops.mesh.primitive_circle_add(
        radius=0.5, location=(offset.x, offset.y + 0.3, offset.z), rotation=(math.radians(-90), 0, 0)
    )
    bpy.context.object.name = "Thrustmaster_Wheel_Rim"
    
    # Материал обода
    mat_name = "SpaceVR_Thrustmaster_Wheel"
    if mat_name not in bpy.data.materials:
        mat = bpy.data.materials.new(name=mat_name)
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes["Principled BSDF"]
        bsdf.inputs['Base Color'].default_value = (0.2, 0.18, 0.15)
        bsdf.inputs['Roughness'].default_value = 0.6
        mat.name = mat_name
    
    bpy.context.object.data.materials.append(bpy.data.materials[mat_name])
    
    # 3. Рулевая колонка (центральный столб)
    bpy.ops.mesh.primitive_cylinder_add(
        radius=0.12, depth=0.6, location=(offset.x, offset.y - 0.2, offset.z), rotation=(math.radians(90), 0, 0)
    )
    bpy.context.object.name = "Thrustmaster_Column"
    
    # Материал колонки
    if mat_name not in bpy.data.materials:
        mat = bpy.data.materials[mat_name]
        bpy.context.object.data.materials.append(mat)
    
    # 4. Добавляем кнопки на колесе (упрощённо)
    for i, btn_pos in enumerate([(0, 0.5), (0.7, 0), (-0.7, 0), (0, -0.5)]):
        bpy.ops.mesh.primitive_uv_grid_add(
            ring_count=1, circle_resolution=24, radius=0.08, align='WORLD', location=(offset.x + btn_pos[0], offset.y + btn_pos[1] + 0.3, offset.z)
        )
        bpy.context.object.name = f"Thrustmaster_Button_{i+1}"
        
        # Материал кнопок с неоновым свечением
        mat_name = f"SpaceVR_Thrustmaster_Button_{i+1}"
        if mat_name not in bpy.data.materials:
            mat = bpy.data.materials.new(name=mat_name)
            mat.use_nodes = True
            bsdf = mat.node_tree.nodes["Principled BSDF"]
            bsdf.inputs['Base Color'].default_value = (0.3, 0.25, 0.2)
            bsdf.inputs['Emission'].default_value = 1.0
            bsdf.inputs['Emission Color'].default_value = Settings.FUTURE_COLOR_2
            bsdf.inputs['Roughness'].default_value = 0.4
            mat.name = mat_name
        
        bpy.context.object.data.materials.append(bpy.data.materials[mat_name])
    
    # Привязываем все части к контейнеру
    bpy.ops.object.select_all(action='DESELECT')
    for obj in bpy.data.objects:
        if obj.name.startswith("Thrustmaster"):
            obj.select_set(True)
    bpy.context.view_layer.objects.active = wheel_container
    
    bpy.context.object.parent = parent_obj
    return wheel_container


def apply_futuristic_material_to_existing(obj):
    """
    Применить футуристичный материал к существующему объекту корабля
    
    Args:
        obj: Объект корабля для модификации
    """
    if not Settings.ADD_FUTURISTIC_ELEMENTS:
        return
    
    # Удаляем старый материал (если есть)
    for slot in obj.data.materials:
        if slot and hasattr(slot, 'use_nodes'):
            node_tree = slot.node_tree
            if "Principled BSDF" in node_tree.nodes:
                bsdf = node_tree.nodes["Principled BSDF"]
                
                # Добавляем эмиссию для футуристичного вида
                bsdf.inputs['Emission'].default_value = 0.3
                bsdf.inputs['Roughness'].default_value = 0.4
                
                # Добавляем легкое свечение
                if 'Emission Color' in bsdf.inputs:
                    bsdf.inputs['Emission Color'].default_value = Settings.FUTURE_COLOR_1


# =============================================================================
# ОСНОВНАЯ ФУНКЦИЯ МОДИФИКАЦИИ
# =============================================================================

def modify_ship_model(ship_name="Ship", cabin_name="Cabin"):
    """
    Основная функция для модификации модели корабля
    
    Args:
        ship_name: Имя основного объекта корабля
        cabin_name: Имя объекта кабины (где будут установлены элементы)
    
    Returns:
        Словарь с созданными объектами и материалами
    """
    created_objects = {}
    created_materials = []
    
    print(f"[*] Модификация корабля: {ship_name}")
    print("[*] Поиск объекта кабины...")
    
    # Ищем объект кабины
    cabin = None
    for obj in bpy.data.objects:
        if ship_name in obj.name and cabin_name in obj.name:
            cabin = obj
            break
    
    if not cabin:
        # Если нет отдельной кабины, ищем главный объект корабля
        for obj in bpy.data.objects:
            if ship_name in obj.name or "Ship" in obj.name:
                cabin = obj
                print(f"[*] Использовал объект: {obj.name}")
                break
    
    if not cabin:
        print("[!] Объект корабля не найден!")
        return {"error": "Корабль не найден"}
    
    print(f"[+] Кабина найдена: {cabin.name}")
    
    # Применяем футуристичный материал к существующим объектам
    if Settings.ADD_FUTURISTIC_ELEMENTS:
        apply_futuristic_material_to_existing(cabin)
        created_materials.append("SpaceVR_Enhanced_Material")
    
    # Добавляем светодиодные полосы
    led_strips = add_led_strip(cabin, count=Settings.LED_STRIP_COUNT)
    for strip in led_strips:
        created_objects[f"LED_{strip.name}"] = strip
    
    # Добавляем сеточную панель
    grid_panel = add_grid_panel(cabin, size=Settings.GRID_PANEL_SIZE)
    if grid_panel:
        created_objects["Grid_Panel"] = grid_panel
    
    # Добавляем Thrustmaster руль
    thrustmaster = add_thrustmaster_wheel(cabin)
    if thrustmaster:
        created_objects["Thrustmaster_Wheel"] = thrustmaster
    
    print(f"\n[*] Модификация завершена!")
    print(f"[+] Создано объектов: {len(created_objects)}")
    print(f"[+] Создано материалов: {len(created_materials)}")
    
    return {
        "cabin": cabin,
        "objects": created_objects,
        "materials": created_materials
    }


# =============================================================================
# ЗАПУСК
# =============================================================================

if __name__ == "__main__":
    print("=" * 60)
    print("SpaceVR Ship Model Modification Script")
    print("=" * 60)
    print(f"\nНастройки:")
    print(f"  - Футуристичные элементы: {Settings.ADD_FUTURISTIC_ELEMENTS}")
    print(f"  - Цвет неона 1: {Settings.FUTURE_COLOR_1}")
    print(f"  - Цвет неона 2: {Settings.FUTURE_COLOR_2}")
    print(f"  - Количество LED полос: {Settings.LED_STRIP_COUNT}")
    print(f"\nЗапуск модификации...")
    
    # Запуск модификации
    result = modify_ship_model(ship_name="Ship", cabin_name="Cabin")
    
    if "error" in result:
        print(result["error"])
    else:
        print("\n" + "=" * 60)
        print("Модификация завершена успешно!")
        print("=" * 60)
        
        # Экспорт для Unity (опционально)
        if input("\nЭкспортировать результат в .fbx для Unity? (y/n): ").lower() == 'y':
            bpy.ops.export_scene.fbx(
                filepath="SpaceVR_Enhanced_Cabin.fbx",
                global_scale=1.0,
                apply_unit_scale=True
            )
            print("[+] Экспорт в SpaceVR_Enhanced_Cabin.fbx завершен!")
