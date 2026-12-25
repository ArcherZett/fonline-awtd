#version 110

#ifdef VERTEX_SHADER
uniform mat4 ProjectionMatrix;

attribute vec2 InPosition;
attribute vec4 InColor;
attribute vec2 InTexCoord;
attribute vec2 InTexEggCoord;

varying vec4 Color;
varying vec2 TexCoord;
varying vec2 TexEggCoord;

void main( void )
{
    gl_Position = ProjectionMatrix * vec4( InPosition, 0.0, 1.0 );
    Color = InColor;
    TexCoord = InTexCoord;
    TexEggCoord = InTexEggCoord;
}
#endif

#ifdef FRAGMENT_SHADER
uniform sampler2D ColorMap;
uniform sampler2D EggMap;

varying vec4 Color;
varying vec2 TexCoord;
varying vec2 TexEggCoord;

void main( void )
{
    // 1. Стандартная отрисовка сцены
    vec4 texColor = texture2D( ColorMap, TexCoord );
    gl_FragColor = texColor * Color;

    // 2. Локальные координаты относительно центра круга (20, 20)
    vec2 p = gl_FragCoord.xy - vec2(20.0, 20.0);
    float dist = length(p);

    if (dist <= 20.0)
    {
        // Черный фоновый круг
        gl_FragColor.rgb = vec3(0.0);
        gl_FragColor.a = 1.0;

        // Геометрия буквы 'T'
        bool topBar = abs(p.x) <= 7.0 && abs(p.y - 6.5) <= 1.5; // Верхняя перекладина
        bool stem   = abs(p.x) <= 1.2 && p.y >= -8.0 && p.y <= 6.5; // Вертикальная стойка

        if (topBar || stem)
        {
            gl_FragColor.rgb = vec3(1.0, 1.0, 0.0); // Ярко-желтый цвет
        }
    }

    // 3. Маскирование через EggMap
    if( TexEggCoord.x != 0.0 )
        gl_FragColor.a *= texture2D( EggMap, TexEggCoord ).a;
}
#endif