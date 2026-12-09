package com.smartfactory.mes;

import java.util.List;
import org.springframework.data.jpa.repository.JpaRepository;

public interface InventoryRepository extends JpaRepository<Inventory, Inventory.Key> {

    List<Inventory> findByIdLocationCodeOrderByUpdatedAt(String locationCode);
}
