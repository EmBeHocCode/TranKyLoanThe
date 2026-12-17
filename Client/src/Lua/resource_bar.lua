-- Read-only cells for server snapshots. Preserve the order supplied by each
-- baseline screen, including a slot whose balance is not available yet.
return function(env,modules,root,values)
    local bar=setmetatable({_container=Layout:create()},{__index=modules("ResourcesFreeCombineUI")})
    function bar:_createCell()
        local cell=setmetatable({},{__index=modules("ResourcesCell")})
        function cell:addChild(layout) self.root=layout.root end
        function cell:resetData(pair)
            self._imgPuls:setVisible(false)
            self._bgImg:setTouchEnabled(false)
            local amount=pair[1]
            local known=type(amount)=="number" or (type(amount)=="string" and amount~="")
            self._numLbl:setText(known and tostring(amount) or "")
            self._numLbl:setVisible(known)
            local icon=ImageView:create()
            icon:loadTexture(pair[2])
            icon:setScale(self._iconContainer:getSize().height/math.max(1,icon:getSize().height))
            self._iconContainer:addChild(icon)
        end
        cell:ctor()
        function cell:getSize() return self.root:getSize() end
        function cell:setPositionX(x) self.root:setPositionX(x) end
        function cell:setPositionY(y) self.root:setPositionY(y) end
        self._container:addChild(cell.root)
        return cell
    end
    function bar:setPosition(pos) self._container:setPosition(pos) end
    -- Do not mutate an inherited global g.config when adapting a new screen.
    if not rawget(env,"config") then env.config=setmetatable({},{__index=env.config}) end
    env.config.fixSize=root:getSize()
    bar:regInfo(values)
    root:addChild(bar._container)
end
